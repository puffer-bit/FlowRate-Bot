namespace Bot.Core.Moderation;

/// <summary>
/// Counts the violations of each user within a sliding window, in the memory of the process: a restart forgets them.
/// Thread-safe.
/// </summary>
public sealed class StrikeTracker(TimeSpan window)
{
    readonly Dictionary<int, List<DateTimeOffset>> _strikes = [];
    readonly Lock _lock = new();

    public TimeSpan Window { get; } = window;

    /// <summary>Records a violation and returns how many the user has within the window, this one included.</summary>
    public int Add(int userId, DateTimeOffset now)
    {
        lock (_lock)
        {
            if (!_strikes.TryGetValue(userId, out var times))
                _strikes[userId] = times = [];

            times.RemoveAll(time => now - time >= Window);
            times.Add(now);

            // Users without recent strikes are dropped, so the map does not grow forever
            if (_strikes.Count > 1024)
            {
                foreach (var (id, list) in _strikes.ToList())
                    if (list.TrueForAll(time => now - time >= Window))
                        _strikes.Remove(id);
            }
            return times.Count;
        }
    }

    /// <summary>What <see cref="Add"/> would return now, without recording anything.</summary>
    public int Peek(int userId, DateTimeOffset now)
    {
        lock (_lock)
            return 1 + (_strikes.TryGetValue(userId, out var times) ? times.Count(time => now - time < Window) : 0);
    }
}
