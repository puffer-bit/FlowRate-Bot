namespace Bot.Core.Moderation;

/// <summary>
/// Stops asking a model that keeps failing, so that every message does not wait for its timeout: after
/// <paramref name="failures"/> failures in a row it is open for <paramref name="pause"/>, then one message tries again.
/// Thread-safe.
/// </summary>
public sealed class CircuitBreaker(int failures, TimeSpan pause)
{
    readonly Lock _lock = new();
    int _failures;
    DateTimeOffset? _openUntil;

    /// <summary>Whether the model is taken as unavailable: open now, or not yet answered after being open.</summary>
    public bool IsOpen
    {
        get
        {
            lock (_lock)
                return _openUntil != null;
        }
    }

    /// <summary>Whether to ask the model now. Past the pause, one call is let through and the pause starts again.</summary>
    public bool CanTry(DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_openUntil is not { } until)
                return true;
            if (now < until)
                return false;
            _openUntil = now + pause;
            return true;
        }
    }

    /// <returns>True when it was open: the model is back.</returns>
    public bool Succeeded()
    {
        lock (_lock)
        {
            var wasOpen = _openUntil != null;
            _failures = 0;
            _openUntil = null;
            return wasOpen;
        }
    }

    /// <returns>True when this failure opens it: the model has just become unavailable.</returns>
    public bool Failed(DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_openUntil != null)
            {
                _openUntil = now + pause;
                return false;
            }
            if (++_failures < failures)
                return false;
            _openUntil = now + pause;
            return true;
        }
    }
}
