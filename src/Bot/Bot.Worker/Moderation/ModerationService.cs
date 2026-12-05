using System.Collections.Concurrent;
using Bot.Localization;
using Bot.Core.Moderation;
using Client.Application.Coordinator;
using Client.Core.Chat;
using Client.Core.Coordinator;
using Client.Core.Sessions;
using Microsoft.Extensions.Options;
using Shared.Enums;
using Shared.Enums.User;
using Shared.Models.DataTransferObjects.ChatSession.Messages.Mentions;

namespace Bot.Worker.Moderation;

/// <summary>
/// Watches the messages of the server channels: one with a forbidden word is deleted, its author frozen for a time
/// that grows with each violation, and warned in the chat and directly, as <see cref="ModerationOptions"/> says.
/// Direct chats and groups are never moderated: the bot does not see the ones it is not in.
/// </summary>
sealed class ModerationService(
    IOptions<ModerationOptions> options,
    IHostEnvironment environment,
    Texts texts,
    TimeProvider time,
    ILogger<ModerationService> logger)
{
    readonly ConcurrentDictionary<int, ChatSessionModel> _chats = new();
    // Messages already acted on: an edit or a reaction raises a message again
    readonly ConcurrentDictionary<long, byte> _handled = new();

    // Set by AttachAsync with moderation on, and _policy with it
    ICoordinatorSession _session = null!;
    ModerationPolicy _policy = null!;
    TimeZoneInfo _zone = TimeZoneInfo.Local;
    int _me;

    /// <summary>Starts watching; nothing when moderation is off. Call once, after the bot connects.</summary>
    public async Task AttachAsync(ICoordinatorSession session)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            logger.LogInformation("Moderation is off");
            return;
        }

        var path = ModerationOptionsValidator.WordsPath(settings, environment);
        var words = WordList.Parse(await File.ReadAllLinesAsync(path));
        if (words.Count == 0)
            logger.LogWarning("Moderation: no words in {Path}, nothing is moderated", path);
        else
            logger.LogInformation("Moderation: {Count} words from {Path}", words.Count, path);

        _policy = new ModerationPolicy(words,
            new ChatScope(settings.Chats.Mode, settings.Chats.Ids),
            new FreezeLadder(settings.FreezeMinutes),
            new StrikeTracker(TimeSpan.FromHours(settings.StrikeWindowHours)),
            settings.ExemptUserIds,
            settings.DeleteMessage);
        if (!string.IsNullOrWhiteSpace(settings.Notify.TimeZone))
            _zone = TimeZoneInfo.FindSystemTimeZoneById(settings.Notify.TimeZone);
        _session = session;
        _me = session.GetCurrentUser().Id;

        await LoadChatsAsync();
        LogPermissions(session.Permissions);

        session.PermissionsChanged += LogPermissions;
        session.ChatSessionAdded += chat => _chats[chat.Id] = chat;
        session.ChatSessionReconfigured += chat => _chats[chat.Id] = chat;
        session.ChatSessionDeleted += id => _chats.TryRemove(id, out _);
        // Raised on the socket thread: decide at once, act in a task
        session.TextMessageAdded += OnMessage;
        session.TextMessageEdited += OnMessage;
    }

    /// <summary>
    /// Whether messages in the chat are moderated: moderation on, a server channel, within Moderation:Chats.
    /// </summary>
    public async Task<bool> CoversAsync(int chatId) =>
        _session != null && _policy.Scope.Covers(chatId) && await ChatAsync(chatId) is { Kind: ChatKind.ServerChannel };

    async Task LoadChatsAsync()
    {
        var result = await _session.GetAllSessions();
        if (!result.Result.IsSuccess)
        {
            logger.LogWarning("Moderation: the channels are unknown ({Error}), they are looked up per message",
                result.Result.Error);
            return;
        }

        // The ids for Moderation:Chats are read here
        foreach (var chat in result.Value!.Sessions.Values.OfType<ChatSessionModel>().OrderBy(chat => chat.Id))
        {
            _chats[chat.Id] = chat;
            if (chat.Kind == ChatKind.ServerChannel)
                logger.LogInformation("Channel {ChatId} «{Name}»: {Moderated}", chat.Id, chat.Name,
                    _policy.Scope.Covers(chat.Id) ? "moderated" : "not moderated");
        }
    }

    void LogPermissions(CoordinatorPermissions permissions)
    {
        if (options.Value.DeleteMessage && !permissions.Has(Permission.ManageMessages))
            logger.LogWarning("Moderation: no Manage messages permission, messages are not deleted");
        if (!permissions.Has(Permission.BanMembers))
            logger.LogWarning("Moderation: no Ban members permission, users are not frozen");
    }

    void OnMessage(int chatId, ChatMessageModel message)
    {
        if (message.SenderUserId == _me || message.IsSystem || message.IsDeleted
            || _handled.ContainsKey(Key(chatId, message.Id)) || string.IsNullOrWhiteSpace(message.TextContent?.Text))
            return;
        _ = ActAsync(chatId, message);
    }

    async Task ActAsync(int chatId, ChatMessageModel message)
    {
        var userId = message.SenderUserId;
        try
        {
            // Direct chats and groups are left alone, before anything is counted
            var chat = await ChatAsync(chatId);
            if (chat is not { Kind: ChatKind.ServerChannel })
                return;

            // The session keeps the user as the server last told: frozen, unfrozen by hand, or thawed at the end
            var user = await _session.GetUser(userId);
            if (user is { State: not UserState.Suspended })
                _policy.Thawed(userId);

            var decision = _policy.Evaluate(chatId, userId, message.TextContent?.Text, time.GetUtcNow());
            if (decision == null || !_handled.TryAdd(Key(chatId, message.Id), 0))
                return;
            if (_handled.Count > 10_000)
                _handled.Clear();

            var name = user?.DisplayName ?? user?.Username ?? $"#{userId}";
            logger.LogInformation(
                "Moderation: {User} ({UserId}) in «{Chat}» ({ChatId}) wrote «{Word}», strike {Strike}",
                name, userId, chat.Name, chatId, decision.Word, decision.Strike);

            if (decision.Delete)
                await RunAsync(_session.DeleteChatMessage(chatId, message.Id), "delete message {0}", message.Id);

            if (decision is not { Freeze: { } freeze, Until: { } until })
                return;
            var result = user == null ? FreezeResult.Failed : await FreezeAsync(user, until);
            if (result == FreezeResult.Failed)
                _policy.Failed(userId, until);
            else
                _policy.Applied(userId, until);
            if (result != FreezeResult.Frozen)
                return;

            var notify = options.Value.Notify;
            var localUntil = TimeZoneInfo.ConvertTime(until, _zone);
            // In the chat {user} is a mention: shown as the current name, and the user is notified of it
            if (notify.Chat)
                await SendAsync(chatId,
                    NotificationText.Format(Template(notify.ChatText, NotificationText.ChatKey), texts,
                        ChatMentions.UserToken(userId), chat.Name, freeze, localUntil, decision.Strike));
            if (notify.Direct)
                await SendDirectAsync(userId,
                    NotificationText.Format(Template(notify.DirectText, NotificationText.DirectKey), texts,
                        name, chat.Name, freeze, localUntil, decision.Strike));
        }
        catch (Exception e)
        {
            logger.LogError(e, "Moderation of message {MessageId} in chat {ChatId} failed", message.Id, chatId);
        }
    }

    // A text of the configuration, else the one of the language
    string Template(string? configured, string key) => string.IsNullOrWhiteSpace(configured) ? texts.Get(key) : configured;

    static long Key(int chatId, int messageId) => (long)chatId << 32 | (uint)messageId;

    async Task<ChatSessionModel?> ChatAsync(int chatId)
    {
        if (_chats.TryGetValue(chatId, out var chat))
            return chat;
        var result = await _session.GetSessionInfo(chatId);
        if (result.Value is not ChatSessionModel found)
            return null;
        return _chats[chatId] = found;
    }

    enum FreezeResult { Frozen, AlreadyFrozen, Failed }

    /// <summary>
    /// Failed when the user stays as they are: no permission, a role not below the bot's, a refusal; AlreadyFrozen for a
    /// longer freeze in place.
    /// </summary>
    async Task<FreezeResult> FreezeAsync(Client.Core.Users.UserModel user, DateTimeOffset until)
    {
        var permissions = _session.Permissions;
        if (!permissions.Has(Permission.BanMembers))
            return FreezeResult.Failed;
        if (!permissions.Outranks(user.RoleIds))
        {
            logger.LogWarning("Moderation: {UserId} is not frozen, their role is not below the bot's", user.Id);
            return FreezeResult.Failed;
        }
        if (user.State == UserState.Suspended && (user.FrozenUntil == null || user.FrozenUntil >= until))
        {
            logger.LogInformation("Moderation: {UserId} is frozen until {Until} already", user.Id,
                user.FrozenUntil?.ToString() ?? "reinstated");
            return FreezeResult.AlreadyFrozen;
        }
        return await RunAsync(_session.SetUserFrozen(user.Id, true, until), "freeze user {0}", user.Id)
            ? FreezeResult.Frozen
            : FreezeResult.Failed;
    }

    Task<bool> SendAsync(int chatId, string text) =>
        RunAsync(_session.SendChatMessage(new NewChatMessage
        {
            ChatId = chatId,
            SenderUserId = _me,
            SentTime = time.GetUtcNow(),
            TextContent = ChatTextContent.FromUserInput(text)
        }), "send to chat {0}", chatId);

    async Task SendDirectAsync(int userId, string text)
    {
        // Opens the direct chat with the user, or returns the one there is
        var result = await _session.CreateConversation(new NewSessionModel("Direct", _me,
            new NewChatSessionOptions(Kind: ChatKind.Direct, MemberIds: [userId])));
        if (!result.Result.IsSuccess)
        {
            logger.LogWarning("Moderation: cannot open a direct chat with {UserId}: {Error}", userId,
                result.Result.Error);
            return;
        }
        await SendAsync(result.Value!.Id, text);
    }

    async Task<bool> RunAsync<T>(Task<RequestResult<T>> request, string what, int id) =>
        Report((await request).Result, what, id);

    async Task<bool> RunAsync(Task<RequestResult> request, string what, int id) => Report(await request, what, id);

    bool Report(RequestResult result, string what, int id)
    {
        if (result.IsSuccess)
            return true;
        logger.LogWarning("Moderation: cannot {What}: {Error}", string.Format(what, id), result.Error);
        return false;
    }
}
