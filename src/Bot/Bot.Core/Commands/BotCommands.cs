using Bot.Localization;

namespace Bot.Core.Commands;

/// <summary>
/// What the moderation does, for /rules: the freeze ladder, its window, whether messages are deleted and whether a
/// model reads them too.
/// </summary>
public sealed record ModerationRules(
    IReadOnlyList<TimeSpan> Freezes,
    TimeSpan StrikeWindow,
    bool DeleteMessage,
    bool Ai = false);

/// <summary>The chat commands of the bot and their replies, free of the FlowRate client.</summary>
/// <param name="texts">The language of the replies.</param>
/// <param name="version">The version /version shows.</param>
/// <param name="rules">What /rules describes; null when moderation is off.</param>
public sealed class BotCommands(Texts texts, string version, ModerationRules? rules)
{
    /// <summary>
    /// The commands in the order /help lists them; the description of /name is the text of "commands.name". /ai takes
    /// arguments and is answered by <see cref="AiCommands"/>.
    /// </summary>
    public static IReadOnlyList<string> Names { get; } = ["/help", "/ping", "/version", "/rules", AiCommands.Name];

    /// <summary>Whether a chat message is a command of the bot: one of <see cref="Names"/>, alone in the message.</summary>
    public static bool IsCommand(string? text) => text != null && Names.Contains(text.Trim());

    /// <summary>The reply to a chat message, or null when it is not a command of the bot.</summary>
    /// <param name="text">The message.</param>
    /// <param name="chatModerated">Whether the moderation watches the chat of the message, for /rules.</param>
    public string? Reply(string? text, bool chatModerated) =>
        text?.Trim() switch
        {
            "/help" => Help(),
            "/ping" => texts.Get("commands.ping.reply"),
            "/version" => texts.Format("commands.version.reply", ("version", version)),
            "/rules" => Rules(chatModerated),
            _ => null
        };

    string Help() =>
        texts.Get("commands.title") + "\n" + string.Join('\n', Names.Select(name =>
            texts.Format("commands.line", ("command", name), ("description", texts.Get($"commands.{name[1..]}")))));

    string Rules(bool chatModerated)
    {
        var text = LadderRules(chatModerated);
        return rules is { Ai: true, Freezes.Count: > 0 } && chatModerated ? text + "\n" + texts.Get("rules.ai") : text;
    }

    string LadderRules(bool chatModerated)
    {
        if (rules is not { Freezes.Count: > 0 })
            return texts.Get("rules.off");
        if (!chatModerated)
            return texts.Get("rules.notModerated");

        var rule = texts.Get(rules.DeleteMessage ? "rules.deleteAndFreeze" : "rules.freeze");
        var freezes = rules.Freezes;
        if (freezes.Count == 1)
            return texts.Format("rules.single", ("rule", rule), ("duration", texts.Duration(freezes[0])));

        var steps = freezes.Select((freeze, i) => texts.Format(i == freezes.Count - 1 ? "rules.lastStep" : "rules.step",
            ("number", i + 1), ("duration", texts.Duration(freeze))));
        return texts.Format("rules.ladder", ("rule", rule), ("window", texts.Duration(rules.StrikeWindow))) + "\n"
               + string.Join('\n', steps);
    }
}
