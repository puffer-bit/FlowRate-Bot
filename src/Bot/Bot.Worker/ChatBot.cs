using System.Reflection;
using Bot.Core.Commands;
using Bot.Localization;
using Bot.Worker.Moderation;
using Client.Application.Coordinator;
using Client.Core.Chat;
using Client.Core.Coordinator;
using Client.Hosting;
using Microsoft.Extensions.Options;

namespace Bot.Worker;

/// <summary>
/// Connects to a FlowRate server, answers the commands of <see cref="BotCommands"/> and <see cref="AiCommands"/> in any
/// chat it can see and starts <see cref="ModerationService"/>.
/// </summary>
sealed class ChatBot(
    FlowRateClientFactory factory,
    IOptions<ServerOptions> serverOptions,
    IOptions<BotOptions> botOptions,
    IOptions<ModerationOptions> moderationOptions,
    Texts texts,
    AvatarSetup avatarSetup,
    ModerationService moderation,
    IHostApplicationLifetime application,
    ILogger<ChatBot> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var (host, port) = (serverOptions.Value.Host, serverOptions.Value.Port);

        await using var client = await factory.CreateAsync(new FlowRateServer(host, port));

        // Banned, device ended, server turned off: exit and let the restart policy start the bot again
        client.Stopped += state =>
        {
            logger.LogError("Client stopped: {State}", state);
            application.StopApplication();
        };

        // The login code is needed once: the device it adds is saved in Storage:Directory
        var code = botOptions.Value.LoginCode;
        var plan = string.IsNullOrWhiteSpace(code) ? null : new LoginCodeLoginPlan(code);
        var state = await client.ConnectAsync(plan, stoppingToken);
        if (state != CoordinatorState.Connected)
        {
            logger.LogError("Not connected: {State}", state);
            application.StopApplication();
            return;
        }

        var session = client.Session;
        var me = session.GetCurrentUser().Id;
        logger.LogInformation("FlowRate Bot {Version} connected to {Host}:{Port}", Version, host, port);

        await avatarSetup.ApplyAsync(session, stoppingToken);
        await moderation.AttachAsync(session);

        var settings = moderationOptions.Value;
        var commands = new BotCommands(texts, Version, settings.Enabled
            ? new ModerationRules(settings.FreezeMinutes.Select(m => TimeSpan.FromMinutes(m)).ToList(),
                TimeSpan.FromHours(settings.StrikeWindowHours), settings.DeleteMessage, settings.Ai.Mode != AiMode.Off)
            : null);
        var aiCommands = new AiCommands(texts);

        // Raised on the socket thread: start the reply and return
        session.TextMessageAdded += (chatId, message) =>
        {
            var text = message.TextContent?.Text;
            if (message.SenderUserId == me)
                return;
            if (AiCommands.Parse(text) is { } ai)
                _ = ReplyAsync(session, me, chatId,
                    async () => await moderation.AiReplyAsync(message.SenderUserId, ai, aiCommands));
            else if (BotCommands.IsCommand(text))
                _ = ReplyAsync(session, me, chatId,
                    async () => commands.Reply(text, await moderation.CoversAsync(chatId)));
        };

        // Until stopped: then the client disconnects as it is disposed
        await Task.Delay(Timeout.Infinite, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    // <Version> of the project; the build adds "+<commit>" to the informational one
    static readonly string Version =
        (typeof(ChatBot).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
         ?? "0.0.0").Split('+')[0];

    async Task ReplyAsync(ICoordinatorSession session, int me, int chatId, Func<Task<string?>> reply)
    {
        try
        {
            if (await reply() is not { } text)
                return;
            var result = await session.SendChatMessage(new NewChatMessage
            {
                ChatId = chatId,
                SenderUserId = me,
                SentTime = DateTimeOffset.UtcNow,
                TextContent = ChatTextContent.FromUserInput(text)
            });
            if (!result.IsSuccess)
                logger.LogWarning("Reply to chat {ChatId} refused: {Error}", chatId, result.Error);
        }
        catch (Exception e)
        {
            logger.LogError(e, "Reply to chat {ChatId} failed", chatId);
        }
    }
}
