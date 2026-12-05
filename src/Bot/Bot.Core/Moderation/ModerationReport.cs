using System.Globalization;
using Bot.Localization;

namespace Bot.Core.Moderation;

/// <summary>
/// The lines of the channel of the moderators (<c>Moderation:LogChatId</c>): what was done about a message, or what
/// would be in shadow mode. A decision of the model quotes the start of the message, so that a moderator can judge
/// it; one of the list does not, since the message holds the word, which is never repeated: it is named by kind only.
/// </summary>
public static class ModerationReport
{
    /// <summary>The longest part of the message quoted.</summary>
    public const int ExcerptLength = 300;

    public static string Format(Texts texts, ModerationDecision decision, string user, string chat, string? message)
    {
        var action = decision switch
        {
            { Freeze: { } freeze, Delete: true } => texts.Format("moderation.log.deleteAndFreeze",
                ("duration", texts.Duration(freeze)), ("strike", Number(decision.Strike))),
            { Freeze: { } freeze } => texts.Format("moderation.log.freeze",
                ("duration", texts.Duration(freeze)), ("strike", Number(decision.Strike))),
            { Delete: true } => texts.Get("moderation.log.delete"),
            _ => texts.Get("moderation.log.report")
        };
        if (decision.Shadow)
            action = texts.Format("moderation.log.shadow", ("action", action));

        var line = texts.Format("moderation.log.line",
            ("user", user),
            ("chat", chat),
            ("reason", texts.Get(decision.Violation.ReasonKey)),
            ("source", texts.Get(decision.Violation.Source == ViolationSource.Words
                ? "moderation.source.words"
                : "moderation.source.ai")),
            ("action", action));
        return string.IsNullOrWhiteSpace(message) || decision.Violation.Source == ViolationSource.Words
            ? line
            : line + "\n> " + Excerpt(message);
    }

    public static string AiUnavailable(Texts texts, string endpoint) =>
        texts.Format("moderation.log.aiDown", ("endpoint", endpoint));

    public static string AiAvailable(Texts texts) => texts.Get("moderation.log.aiUp");

    static string Excerpt(string message)
    {
        var flat = string.Join(' ', message.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();
        return flat.Length <= ExcerptLength ? flat : flat[..ExcerptLength] + "…";
    }

    static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
