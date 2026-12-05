namespace Bot.Core.Moderation;

/// <summary>How long a user is frozen for the n-th violation within the window; past the last step, the last one.</summary>
public sealed class FreezeLadder
{
    readonly TimeSpan[] _steps;

    public FreezeLadder(IEnumerable<int> minutes)
    {
        _steps = minutes.Select(m => TimeSpan.FromMinutes(m)).ToArray();
        if (_steps.Length == 0 || _steps.Any(step => step <= TimeSpan.Zero))
            throw new ArgumentException("At least one step, each longer than zero", nameof(minutes));
    }

    /// <param name="strike">1 for the first violation within the window.</param>
    public TimeSpan For(int strike) => _steps[Math.Clamp(strike, 1, _steps.Length) - 1];
}
