namespace Bot.Core.Moderation;

public enum ChatScopeMode
{
    /// <summary>Every server channel.</summary>
    All,

    /// <summary>Only the listed channels.</summary>
    Include,

    /// <summary>Every server channel but the listed ones.</summary>
    Exclude
}

/// <summary>Which server channels are moderated.</summary>
public sealed class ChatScope(ChatScopeMode mode, IEnumerable<int> chatIds)
{
    readonly HashSet<int> _chatIds = [..chatIds];

    public ChatScopeMode Mode { get; } = mode;

    public bool Covers(int chatId) => Mode switch
    {
        ChatScopeMode.Include => _chatIds.Contains(chatId),
        ChatScopeMode.Exclude => !_chatIds.Contains(chatId),
        _ => true
    };
}
