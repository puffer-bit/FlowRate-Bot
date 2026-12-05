using Bot.Core.Moderation;

namespace Bot.Ai;

/// <summary>A change of whether the model answers, for the caller to tell once, not with every message.</summary>
public enum Availability
{
    /// <summary>As it was.</summary>
    Unchanged,

    /// <summary>This failure made it taken as unavailable: it is left alone for a pause.</summary>
    Lost,

    /// <summary>It answers again after being unavailable.</summary>
    Restored
}

/// <summary>What asking the model gave.</summary>
/// <param name="Answered">False when the model failed or was not asked: the message is left to the list of words.</param>
/// <param name="Violation">Null for a clean message, or when not answered.</param>
/// <param name="Error">Why it did not answer; null when it did, or when it was not asked.</param>
public readonly record struct ClassifierAnswer(
    bool Answered,
    Violation? Violation,
    string? Error,
    Availability Change);

/// <summary>
/// Asks a model and never throws: a failure is an answer not given. After <paramref name="failures"/> failures in a
/// row the model is not asked for <paramref name="pause"/>, so that every message does not wait for its timeout, then
/// one message tries again. Counts what it did, for /ai status. Thread-safe.
/// </summary>
public sealed class ResilientClassifier(
    IMessageClassifier model,
    TimeProvider time,
    int failures = 3,
    TimeSpan? pause = null)
{
    readonly CircuitBreaker _breaker = new(failures, pause ?? TimeSpan.FromMinutes(1));
    long _checked, _flagged, _skipped;

    /// <summary>False while the model is taken as unavailable.</summary>
    public bool Available => !_breaker.IsOpen;

    /// <summary>Messages the model answered about.</summary>
    public long Checked => Interlocked.Read(ref _checked);

    /// <summary>Of them, the ones it found a violation in.</summary>
    public long Flagged => Interlocked.Read(ref _flagged);

    /// <summary>Messages not checked: the model failed or was left alone.</summary>
    public long Skipped => Interlocked.Read(ref _skipped);

    /// <param name="force">Ask even while the model is taken as unavailable: a moderator checking that it is back.</param>
    public async Task<ClassifierAnswer> AskAsync(string text, bool force, CancellationToken cancellationToken)
    {
        if (!force && !_breaker.CanTry(time.GetUtcNow()))
        {
            Interlocked.Increment(ref _skipped);
            return new ClassifierAnswer(false, null, null, Availability.Unchanged);
        }

        try
        {
            var violation = await model.ClassifyAsync(text, cancellationToken);
            Interlocked.Increment(ref _checked);
            if (violation != null)
                Interlocked.Increment(ref _flagged);
            return new ClassifierAnswer(true, violation, null,
                _breaker.Succeeded() ? Availability.Restored : Availability.Unchanged);
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
        {
            Interlocked.Increment(ref _skipped);
            return new ClassifierAnswer(false, null, e.Message,
                _breaker.Failed(time.GetUtcNow()) ? Availability.Lost : Availability.Unchanged);
        }
    }
}
