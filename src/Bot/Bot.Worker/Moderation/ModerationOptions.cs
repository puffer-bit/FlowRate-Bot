using Bot.Ai;
using Bot.Core.Commands;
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

    /// <summary>
    /// The channel of the moderators: what the moderation does, and in shadow mode what it would do, is written
    /// there. Null for none.
    /// </summary>
    public int? LogChatId { get; set; }

    public AiOptions Ai { get; set; } = new();
}

/// <summary>
/// The "Moderation:Ai" section: a guard model behind an OpenAI-compatible API (Ollama, LM Studio, llama.cpp, vLLM, a
/// cloud service) that checks the messages the list of words lets through; reached by Bot.Ai.
/// </summary>
sealed class AiOptions
{
    public AiMode Mode { get; set; } = AiMode.Off;

    /// <summary>The base address of the API, with its version: "http://192.168.1.50:11434/v1" for Ollama.</summary>
    public string? Endpoint { get; set; }

    /// <summary>The model as the server names it: "qwen3guard:0.6b".</summary>
    public string? Model { get; set; }

    /// <summary>Sent as a bearer token, for a cloud service; empty for a local server.</summary>
    public string? ApiKey { get; set; }

    /// <summary>How long one message may wait for the answer of the model.</summary>
    public double TimeoutSeconds { get; set; } = 10;

    /// <summary>Messages waiting for the model; past it, new ones are checked by the list of words only.</summary>
    public int QueueSize { get; set; } = 100;

    /// <summary>What is done about a message the model is not sure about.</summary>
    public ControversialAction Controversial { get; set; } = ControversialAction.Log;

    /// <summary>The connection of Bot.Ai, from settings the validator has passed.</summary>
    public AiConnection Connection() =>
        new(new Uri(Endpoint!), Model!, string.IsNullOrWhiteSpace(ApiKey) ? null : ApiKey,
            TimeSpan.FromSeconds(TimeoutSeconds));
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
        if (options.LogChatId is <= 0)
            errors.Add("Moderation:LogChatId must be a channel id, above 0");

        var ai = options.Ai;
        if (ai.Mode != AiMode.Off)
        {
            if (!Uri.TryCreate(ai.Endpoint, UriKind.Absolute, out var endpoint)
                || endpoint.Scheme is not ("http" or "https"))
                errors.Add($"Moderation:Ai:Endpoint must be an http or https address, not \"{ai.Endpoint}\"");
            if (string.IsNullOrWhiteSpace(ai.Model))
                errors.Add("Moderation:Ai:Model is empty");
            if (ai.TimeoutSeconds is <= 0 or > 300)
                errors.Add("Moderation:Ai:TimeoutSeconds must be above 0 and at most 300");
            if (ai.QueueSize < 1)
                errors.Add("Moderation:Ai:QueueSize must be at least 1");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }

    public static string WordsPath(ModerationOptions options, IHostEnvironment environment) =>
        Path.GetFullPath(options.WordsFile!, environment.ContentRootPath);
}
