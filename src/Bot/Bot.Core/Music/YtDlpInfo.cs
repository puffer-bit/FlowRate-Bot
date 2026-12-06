using System.Globalization;

namespace Bot.Core.Music;

/// <summary>What yt-dlp tells of a link before playing it.</summary>
/// <param name="Duration">Null when the site does not tell it.</param>
/// <param name="IsLive">A live stream: it never ends.</param>
public sealed record YtDlpInfo(string Title, TimeSpan? Duration, bool IsLive)
{
    /// <summary>
    /// The yt-dlp output template that <see cref="Parse"/> reads: one line, the title last, since it may hold a tab.
    /// </summary>
    public const string PrintTemplate = "%(is_live)s\t%(duration)s\t%(title)s";

    /// <summary>
    /// Reads the first line yt-dlp printed with <see cref="PrintTemplate"/>, or null when it is not such a line.
    /// A field yt-dlp does not know is "NA".
    /// </summary>
    public static YtDlpInfo? Parse(string? output)
    {
        var line = output?.Split('\n', 2)[0].TrimEnd('\r');
        var fields = line?.Split('\t', 3);
        if (fields is not { Length: 3 })
            return null;

        var (live, duration, title) = (fields[0], fields[1], fields[2].Trim());
        if (live is not ("True" or "False" or "NA") || title.Length == 0 || title == "NA")
            return null;

        TimeSpan? length = null;
        if (duration != "NA")
        {
            if (!double.TryParse(duration, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
                || seconds < 0 || double.IsInfinity(seconds) || double.IsNaN(seconds))
                return null;
            length = TimeSpan.FromSeconds(seconds);
        }

        return new YtDlpInfo(title, length, live == "True");
    }
}
