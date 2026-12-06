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
}
