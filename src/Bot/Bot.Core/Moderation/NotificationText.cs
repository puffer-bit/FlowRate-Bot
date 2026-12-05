using System.Globalization;
using Bot.Localization;

namespace Bot.Core.Moderation;

/// <summary>
/// Fills a warning template: {user}, {chat}, {duration}, {until}, {strike} and {reason}. The forbidden word is never
/// part of it: {reason} names only what kind of violation it is ("a forbidden word", "insults", ...).
/// The template is plain text, not an ICU message, so one from the configuration needs no escaping.
/// </summary>
public static class NotificationText
{
    public const string ChatKey = "moderation.notify.chat";
    public const string DirectKey = "moderation.notify.direct";

    /// <param name="texts">The language of {duration} and {until}.</param>
    /// <param name="reason">The text of <see cref="Violation.ReasonKey"/>.</param>
    public static string Format(string template, Texts texts, string user, string chat, TimeSpan duration,
        DateTimeOffset until, int strike, string reason = "") =>
        template
            .Replace("{user}", user)
            .Replace("{chat}", chat)
            .Replace("{duration}", texts.Duration(duration))
            .Replace("{until}", texts.DateTime(until))
            .Replace("{strike}", strike.ToString(CultureInfo.InvariantCulture))
            .Replace("{reason}", reason);
}
