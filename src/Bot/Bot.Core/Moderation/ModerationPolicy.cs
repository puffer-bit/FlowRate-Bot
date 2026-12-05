namespace Bot.Core.Moderation;

/// <summary>What to do about a message that breaks the list.</summary>
/// <param name="Word">The entry of the list it broke, for the log.</param>
/// <param name="Strike">The violation of the user within the window it is, from 1; 0 for one not counted.</param>
/// <param name="Freeze">How long to freeze the author; null for no freeze.</param>
public sealed record ModerationDecision(string Word, bool Delete, int Strike, TimeSpan? Freeze, DateTimeOffset? Until);

/// <summary>
/// Decides about the messages of the server channels. Violations sent while the user is frozen by an earlier one
/// are not counted: a burst of messages is one freeze, not the whole ladder at once. The freeze it remembers is only
/// its decision: the caller tells it whether the server applied it (<see cref="Applied"/>, <see cref="Failed"/>) and
/// when the user is no longer frozen there (<see cref="Thawed"/>), so a freeze lifted early or never applied does not
/// keep the next violations from counting. Thread-safe.
/// </summary>
public sealed class ModerationPolicy(
    WordList words,
    ChatScope scope,
    FreezeLadder ladder,
    StrikeTracker strikes,
    IEnumerable<int> exemptUserIds,
    bool deleteMessage)
{
    readonly HashSet<int> _exempt = [..exemptUserIds];
    readonly Dictionary<int, Freeze> _frozen = [];
    readonly Lock _lock = new();

    public ChatScope Scope => scope;

    /// <summary>Null when the message is left alone.</summary>
    public ModerationDecision? Evaluate(int chatId, int userId, string? text, DateTimeOffset now)
    {
        if (_exempt.Contains(userId) || !scope.Covers(chatId) || words.Match(text) is not { } word)
            return null;

        lock (_lock)
        {
            if (_frozen.TryGetValue(userId, out var frozen) && frozen.Until > now)
                return new ModerationDecision(word, deleteMessage, Strike: 0, Freeze: null, Until: null);

            var strike = strikes.Add(userId, now);
            var freeze = ladder.For(strike);
            var until = now + freeze;
            _frozen[userId] = new Freeze(until, Applied: false);
            if (_frozen.Count > 1024)
                foreach (var (id, old) in _frozen.ToList())
                    if (old.Until <= now)
                        _frozen.Remove(id);
            return new ModerationDecision(word, deleteMessage, strike, freeze, until);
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
