namespace Bot.Core.Moderation;

/// <summary>A model that tells whether a message breaks the rules. The implementations live in Bot.Worker.</summary>
public interface IMessageClassifier
{
    /// <returns>Null for a clean message.</returns>
    /// <exception cref="Exception">Any failure to get an answer: the caller treats the message as clean.</exception>
    Task<Violation?> ClassifyAsync(string text, CancellationToken cancellationToken);
}
