using Bot.Core.Moderation;
using Microsoft.Extensions.Options;

namespace Bot.Worker.Moderation;

/// <summary>The "Moderation" section of appsettings.json.</summary>
sealed class ModerationOptions
{
    public const string Section = "Moderation";

    public bool Enabled { get; set; }

    /// <summary>The forbidden words, relative to the folder of the bot or absolute; see <see cref="WordList"/>.</summary>
    public string? WordsFile { get; set; }

    public ChatScopeOptions Chats { get; set; } = new();

    /// <summary>Whether the message is deleted; the author is frozen either way.</summary>
    public bool DeleteMessage { get; set; } = true;

    /// <summary>
    /// The freeze for the 1st, 2nd, ... violation within <see cref="StrikeWindowHours"/>; the last one repeats.
    /// No default: the configuration binder adds to a list instead of replacing it.
    /// </summary>
    public List<int> FreezeMinutes { get; set; } = [];

    public double StrikeWindowHours { get; set; } = 24;

    public List<int> ExemptUserIds { get; set; } = [];

    public NotifyOptions Notify { get; set; } = new();
}

/// <summary>The "Moderation:Chats" section: the server channels moderated, by id.</summary>
sealed class ChatScopeOptions
{
    public ChatScopeMode Mode { get; set; } = ChatScopeMode.All;

    public List<int> Ids { get; set; } = [];
}

/// <summary>The "Moderation:Notify" section: the warnings, each turned on and off on its own.</summary>
sealed class NotifyOptions
{
    /// <summary>A message in the chat of the violation.</summary>
    public bool Chat { get; set; } = true;

    /// <summary>A direct message to the author.</summary>
    public bool Direct { get; set; } = true;

    /// <summary>The warning in the chat; empty for the one of <c>Bot:Language</c>.</summary>
    public string? ChatText { get; set; }

    /// <summary>The direct warning; empty for the one of <c>Bot:Language</c>.</summary>
    public string? DirectText { get; set; }

    /// <summary>The time zone of {until}, as an IANA id ("Europe/Moscow"); empty for the zone of the machine.</summary>
    public string? TimeZone { get; set; }
}

/// <summary>Refuses to start with moderation on and a configuration it cannot work with.</summary>
sealed class ModerationOptionsValidator(IHostEnvironment environment) : IValidateOptions<ModerationOptions>
{
    public ValidateOptionsResult Validate(string? name, ModerationOptions options)
    {
        if (!options.Enabled)
            return ValidateOptionsResult.Success;

        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(options.WordsFile))
            errors.Add("Moderation:WordsFile is empty");
        else if (!File.Exists(WordsPath(options, environment)))
            errors.Add($"Moderation:WordsFile: no file {WordsPath(options, environment)}");

        if (options.Chats.Mode == ChatScopeMode.Include && options.Chats.Ids.Count == 0)
            errors.Add("Moderation:Chats:Mode is Include, but Moderation:Chats:Ids is empty");
        if (options.FreezeMinutes.Count == 0 || options.FreezeMinutes.Any(m => m <= 0))
            errors.Add("Moderation:FreezeMinutes needs at least one step, each above 0");
        if (options.StrikeWindowHours <= 0)
            errors.Add("Moderation:StrikeWindowHours must be above 0");
        if (!string.IsNullOrWhiteSpace(options.Notify.TimeZone)
            && !TimeZoneInfo.TryFindSystemTimeZoneById(options.Notify.TimeZone, out _))
            errors.Add($"Moderation:Notify:TimeZone: unknown zone {options.Notify.TimeZone}");

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }

    public static string WordsPath(ModerationOptions options, IHostEnvironment environment) =>
        Path.GetFullPath(options.WordsFile!, environment.ContentRootPath);
}
