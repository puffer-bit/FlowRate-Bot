namespace Bot.Core.Moderation;

/// <summary>What to do about a message that breaks the rules.</summary>
/// <param name="Violation">What it broke, and what found it.</param>
/// <param name="Delete">Whether to delete the message.</param>
/// <param name="Strike">The violation of the user within the window it is, from 1; 0 for one not counted.</param>
/// <param name="Freeze">How long to freeze the author; null for no freeze.</param>
/// <param name="Shadow">Only to report: nothing is done, nothing is counted.</param>
public sealed record ModerationDecision(
    Violation Violation,
    bool Delete,
    int Strike,
    TimeSpan? Freeze,
    DateTimeOffset? Until,
    bool Shadow = false);

/// <summary>
/// Decides about the messages of the server channels. Violations sent while the user is frozen by an earlier one
/// are not counted: a burst of messages is one freeze, not the whole ladder at once. The freeze it remembers is only
/// its decision: the caller tells it whether the server applied it (<see cref="Applied"/>, <see cref="Failed"/>) and
/// when the user is no longer frozen there (<see cref="Thawed"/>), so a freeze lifted early or never applied does not
/// keep the next violations from counting. Thread-safe.
/// </summary>
/// <param name="controversial">What is done about a <see cref="ViolationLevel.Controversial"/> violation.</param>
public sealed class ModerationPolicy(
    WordList words,
    ChatScope scope,
    FreezeLadder ladder,
    StrikeTracker strikes,
    IEnumerable<int> exemptUserIds,
    bool deleteMessage,
    ControversialAction controversial = ControversialAction.Log)
{
    readonly HashSet<int> _exempt = [..exemptUserIds];
    readonly Dictionary<int, Freeze> _frozen = [];
    readonly Lock _lock = new();

    public ChatScope Scope => scope;

    /// <summary>Whether the messages of the user in the chat are moderated at all.</summary>
    public bool Watches(int chatId, int userId) => !_exempt.Contains(userId) && scope.Covers(chatId);

    /// <summary>The violation of the list of words; null for a clean text.</summary>
    public Violation? Match(string? text) => words.Match(text) is { } entry ? Violation.Word(entry) : null;

    /// <summary>
    /// Whether a text is worth asking a model about: at least two letters. Emoji, digits and "+" are left to the list.
    /// </summary>
    public static bool WorthClassifying(string? text) => text != null && text.Count(char.IsLetter) >= 2;

    /// <summary>Checks the text against the list of words and decides. Null when the message is left alone.</summary>
    public ModerationDecision? Evaluate(int chatId, int userId, string? text, DateTimeOffset now) =>
        Watches(chatId, userId) && Match(text) is { } violation ? Decide(chatId, userId, violation, now) : null;

    /// <summary>Decides about a violation found by any source. Null when the message is left alone.</summary>
    /// <param name="shadow">
    /// Decide as if, but change nothing: the strike is the one it would be, and the user is not taken as frozen.
    /// </param>
    public ModerationDecision? Decide(int chatId, int userId, Violation violation, DateTimeOffset now,
        bool shadow = false)
    {
        if (!Watches(chatId, userId))
            return null;

        if (violation.Level == ViolationLevel.Controversial)
            return controversial switch
            {
                ControversialAction.Log => new ModerationDecision(violation, Delete: false, 0, null, null, shadow),
                ControversialAction.Delete => new ModerationDecision(violation, deleteMessage, 0, null, null, shadow),
                _ => null
            };

        lock (_lock)
        {
            if (_frozen.TryGetValue(userId, out var frozen) && frozen.Until > now)
                return new ModerationDecision(violation, deleteMessage, Strike: 0, Freeze: null, Until: null, shadow);

            if (shadow)
            {
                var next = strikes.Peek(userId, now);
                var would = ladder.For(next);
                return new ModerationDecision(violation, deleteMessage, next, would, now + would, Shadow: true);
            }

            var strike = strikes.Add(userId, now);
            var freeze = ladder.For(strike);
            var until = now + freeze;
            _frozen[userId] = new Freeze(until, Applied: false);
            if (_frozen.Count > 1024)
                foreach (var (id, old) in _frozen.ToList())
                    if (old.Until <= now)
                        _frozen.Remove(id);
            return new ModerationDecision(violation, deleteMessage, strike, freeze, until);
        }
    }

    /// <summary>The server froze the user as decided, until <paramref name="until"/>, or longer already.</summary>
    public void Applied(int userId, DateTimeOffset until)
    {
        lock (_lock)
            if (_frozen.TryGetValue(userId, out var frozen) && frozen.Until == until)
                _frozen[userId] = frozen with { Applied = true };
    }

    /// <summary>The freeze until <paramref name="until"/> was not applied: the next violation counts.</summary>
    public void Failed(int userId, DateTimeOffset until)
    {
        lock (_lock)
            if (_frozen.TryGetValue(userId, out var frozen) && frozen.Until == until)
                _frozen.Remove(userId);
    }

    /// <summary>
    /// The server says the user is not frozen: lifted early, or over. Forgets an applied freeze only: before the server
    /// applies one, the user is not frozen there yet, and the messages of the burst still come in.
    /// </summary>
    public void Thawed(int userId)
    {
        lock (_lock)
            if (_frozen.TryGetValue(userId, out var frozen) && frozen.Applied)
                _frozen.Remove(userId);
    }

    readonly record struct Freeze(DateTimeOffset Until, bool Applied);
}
