using System.Globalization;
using Bot.Core.Moderation;
using Bot.Localization;

namespace Bot.Core.Commands;

/// <summary>What the model of <c>Moderation:Ai</c> does.</summary>
public enum AiMode
{
    /// <summary>Not asked.</summary>
    Off,

    /// <summary>Asked, and what it finds only reported to the moderators: nothing is deleted or counted.</summary>
    Shadow,

    /// <summary>Asked, and acted on as the list of words is.</summary>
    Enforce
}

/// <summary>The state of the AI moderation, for /ai status.</summary>
/// <param name="Available">False while the model does not answer and only the list of words is checked.</param>
/// <param name="Checked">Messages the model answered about since the start.</param>
/// <param name="Flagged">Of them, the ones it found a violation in.</param>
/// <param name="Queued">Messages waiting for the model now.</param>
/// <param name="Dropped">Messages not checked since the start: the queue was full or the model unavailable.</param>
public sealed record AiStatus(
    AiMode Mode,
    string Model,
    string Endpoint,
    bool Available,
    long Checked,
    long Flagged,
    int Queued,
    long Dropped);

/// <summary>A parsed /ai command.</summary>
public abstract record AiCommand
{
    /// <summary>"/ai status".</summary>
    public sealed record Status : AiCommand;

    /// <summary>"/ai test &lt;text&gt;": the text is checked by the model, nothing is done about it.</summary>
    public sealed record Test(string Text) : AiCommand;

    /// <summary>"/ai" alone or with something else: the usage.</summary>
    public sealed record Usage : AiCommand;
}

/// <summary>
/// The /ai command of the moderators and its replies, free of the FlowRate client: the caller checks who may use it,
/// asks the model and passes the outcome here.
/// </summary>
public sealed class AiCommands(Texts texts)
{
    public const string Name = "/ai";

    /// <summary>Null when the message is not an /ai command.</summary>
    public static AiCommand? Parse(string? text)
    {
        var trimmed = text?.Trim();
        if (trimmed == null || !trimmed.StartsWith(Name, StringComparison.Ordinal))
            return null;
        if (trimmed.Length == Name.Length)
            return new AiCommand.Usage();
        if (!char.IsWhiteSpace(trimmed[Name.Length]))
            return null;

        var rest = trimmed[Name.Length..].TrimStart();
        var end = rest.IndexOfAny([' ', '\t', '\n', '\r']);
        var verb = end < 0 ? rest : rest[..end];
        var argument = end < 0 ? "" : rest[end..].Trim();
        return verb switch
        {
            "status" when argument.Length == 0 => new AiCommand.Status(),
            "test" when argument.Length > 0 => new AiCommand.Test(argument),
            _ => new AiCommand.Usage()
        };
    }

    public string Usage() => texts.Get("ai.usage");

    public string NotAllowed() => texts.Get("ai.notAllowed");

    public string Off() => texts.Get("ai.off");

    public string Status(AiStatus status) =>
        texts.Format("ai.status",
            ("mode", texts.Get(status.Mode == AiMode.Enforce ? "ai.mode.enforce" : "ai.mode.shadow")),
            ("model", status.Model),
            ("endpoint", status.Endpoint),
            ("state", texts.Get(status.Available ? "ai.state.available" : "ai.state.unavailable")),
            ("checked", Number(status.Checked)),
            ("flagged", Number(status.Flagged)),
            ("queued", Number(status.Queued)),
            ("dropped", Number(status.Dropped)));

    /// <param name="violation">Null for a clean text.</param>
    public string TestResult(Violation? violation) =>
        violation == null
            ? texts.Get("ai.test.safe")
            : texts.Format("ai.test.violation",
                ("level", texts.Get(violation.Level == ViolationLevel.Unsafe ? "ai.level.unsafe" : "ai.level.controversial")),
                ("reason", texts.Get(violation.ReasonKey)));

    public string TestFailed() => texts.Get("ai.test.failed");

    // As text: a number would be formatted by ICU with the grouping of the locale
    static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
