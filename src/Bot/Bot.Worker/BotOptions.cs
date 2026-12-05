using System.ComponentModel.DataAnnotations;
using Bot.Localization;
using Microsoft.Extensions.Options;

namespace Bot.Worker;

/// <summary>The FlowRate server the bot connects to: the "Server" section of appsettings.json.</summary>
sealed class ServerOptions
{
    public const string Section = "Server";

    /// <summary>A domain or an IP, without scheme or port.</summary>
    [Required]
    public string Host { get; set; } = "127.0.0.1";

    [Range(1, 65535)]
    public int Port { get; set; } = 26666;
}

/// <summary>The account of the bot: the "Bot" section of appsettings.json.</summary>
sealed class BotOptions
{
    public const string Section = "Bot";

    /// <summary>The name of the device the bot adds to its account, shown in the device list.</summary>
    [Required]
    public string DeviceName { get; set; } = "FlowRate Bot";

    /// <summary>
    /// The login code of the bot from the control panel. Needed on the first start only: the device it adds is saved
    /// in <see cref="StorageOptions.Directory"/> and used from then on.
    /// </summary>
    public string? LoginCode { get; set; }

    /// <summary>
    /// The language of what the bot writes in chats: "en", "ru", one of Bot.Localization/Languages. One for the
    /// whole bot, whoever it answers.
    /// </summary>
    [Required]
    public string Language { get; set; } = Texts.InvariantCode;

    /// <summary>The avatar the bot puts on its profile when it logs in.</summary>
    public AvatarOptions Avatar { get; set; } = new();
}

/// <summary>Refuses to start with a language the bot has no texts for.</summary>
sealed class BotOptionsValidator : IValidateOptions<BotOptions>
{
    public ValidateOptionsResult Validate(string? name, BotOptions options) =>
        Texts.For(options.Language) != null
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail($"Bot:Language: no language {options.Language}, only "
                                         + string.Join(", ", Texts.Languages.Select(language => language.Code)));
}

/// <summary>The "Bot:Avatar" section of appsettings.json.</summary>
sealed class AvatarOptions
{
    /// <summary>
    /// An image file (PNG, JPEG, WebP, an animated GIF), relative to the folder of the bot or absolute. Empty leaves
    /// the avatar on the server as it is.
    /// </summary>
    public string? Path { get; set; }

    /// <summary>
    /// False sets it only when the profile on the server has no avatar, so one changed in the client stays. True
    /// sets it on every login, over any avatar on the server.
    /// </summary>
    public bool Force { get; set; }
}

/// <summary>Where the bot keeps its state: the "Storage" section of appsettings.json.</summary>
sealed class StorageOptions
{
    public const string Section = "Storage";

    /// <summary>
    /// The folder of the saved device, its key and the trusted certificates. Empty keeps them in memory, so each start
    /// logs in anew and adds a device. Whoever reads the folder may log in as the bot.
    /// </summary>
    public string? Directory { get; set; }
}
