using Microsoft.Extensions.Options;
using System.ComponentModel.DataAnnotations;

namespace Bot.Worker.Music;

/// <summary>The music of /play and /stop: the "Music" section of appsettings.json.</summary>
sealed class MusicOptions
{
    public const string Section = "Music";

    /// <summary>Off by default: /play and /stop then only say that the music is off.</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// The folder /play takes files from, by their name in it, relative to the folder of the bot or absolute. Nothing
    /// outside it is played.
    /// </summary>
    [Required]
    public string Directory { get; set; } = "songs";

    /// <summary>Whether /play also takes http and https links: a file or a stream such as a radio.</summary>
    public bool AllowLinks { get; set; }

    /// <summary>The gain of the music, 1 keeps it as it is.</summary>
    [Range(0.0, 2.0)]
    public double Volume { get; set; } = 1;

    /// <summary>
    /// Decode with the GStreamer installed on the system rather than the runtime of the client next to the bot
    /// (FlowRate.Client.GStreamer.Runtime.&lt;rid&gt;), for a platform the runtime packages do not cover.
    /// </summary>
    public bool UseInstalledGStreamer { get; set; }

    /// <summary>Links of YouTube, VK and the like, played through yt-dlp.</summary>
    public YtDlpOptions YtDlp { get; set; } = new();
}

/// <summary>
/// The "Music:YtDlp" section: links of the sites of <see cref="Hosts"/> are pages, not sounds; yt-dlp finds their
/// sound and downloads it as it plays, through <see cref="Proxy"/> when set.
/// </summary>
sealed class YtDlpOptions
{
    /// <summary>Off by default: such links then go to GStreamer as they are, which cannot play a page.</summary>
    public bool Enabled { get; set; }

    /// <summary>The yt-dlp program: a path, or a name looked up in PATH.</summary>
    public string Path { get; set; } = "yt-dlp";

    /// <summary>The sites whose links go through yt-dlp, each with its subdomains.</summary>
    public string[] Hosts { get; set; } = ["youtube.com", "youtu.be", "vk.com", "vk.ru", "vkvideo.ru"];

    /// <summary>How long yt-dlp may take to tell what a link is.</summary>
    public int TimeoutSeconds { get; set; } = 20;

    /// <summary>Longer tracks are refused; 0 takes any length. Live streams are always refused.</summary>
    public int MaxDurationMinutes { get; set; } = 30;

    /// <summary>
    /// The proxy of yt-dlp, for both reading the page and downloading the sound: http://, https:// or socks5://,
    /// with user:password@ when needed. Null goes direct. Kept out of appsettings.json in the repository.
    /// </summary>
    public string? Proxy { get; set; }

    /// <summary>
    /// A cookies.txt (Netscape format) of an account, for videos that need a login or for a server the site takes
    /// for a bot; relative to the folder of the bot or absolute. Null sends none.
    /// </summary>
    public string? CookiesFile { get; set; }
}

sealed class MusicOptionsValidator : IValidateOptions<MusicOptions>
{
    public ValidateOptionsResult Validate(string? name, MusicOptions options)
    {
        var ytDlp = options.YtDlp;
        if (!options.Enabled || !ytDlp.Enabled)
            return ValidateOptionsResult.Success;

        List<string> failures = [];
        if (!options.AllowLinks)
            failures.Add("Music:YtDlp:Enabled needs Music:AllowLinks");
        if (string.IsNullOrWhiteSpace(ytDlp.Path))
            failures.Add("Music:YtDlp:Path is empty");
        if (ytDlp.Hosts.All(string.IsNullOrWhiteSpace))
            failures.Add("Music:YtDlp:Hosts is empty");
        if (ytDlp.TimeoutSeconds is < 1 or > 300)
            failures.Add("Music:YtDlp:TimeoutSeconds must be 1 to 300");
        if (ytDlp.MaxDurationMinutes < 0)
            failures.Add("Music:YtDlp:MaxDurationMinutes must be 0 or more");
        if (!string.IsNullOrWhiteSpace(ytDlp.Proxy)
            && !(Uri.TryCreate(ytDlp.Proxy, UriKind.Absolute, out var proxy)
                 && proxy.Scheme is "http" or "https" or "socks4" or "socks4a" or "socks5" or "socks5h"))
            failures.Add("Music:YtDlp:Proxy must be an http, https or socks URI");
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
