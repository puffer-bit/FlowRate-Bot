namespace Bot.Core.Music;

public enum MusicAction
{
    /// <summary>/play with a file or a link; without one, the list of the files.</summary>
    Play,

    /// <summary>/stop: the music stops and the bot leaves the voice channel.</summary>
    Stop
}

/// <summary>A music command of a chat message: /play [file or link], /stop.</summary>
/// <param name="Source">What /play names, trimmed; null when it names nothing.</param>
public sealed record MusicCommand(MusicAction Action, string? Source = null)
{
    /// <summary>The music command of a chat message, or null when it is not one.</summary>
    public static MusicCommand? Parse(string? text)
    {
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return null;
        if (trimmed == "/stop")
            return new MusicCommand(MusicAction.Stop);
        if (trimmed == "/play")
            return new MusicCommand(MusicAction.Play);
        if (trimmed.StartsWith("/play", StringComparison.Ordinal) && char.IsWhiteSpace(trimmed[5]))
            return new MusicCommand(MusicAction.Play, trimmed[5..].Trim());
        return null;
    }
}

/// <summary>What /play may play: a file of the music folder, or an http(s) link where links are allowed.</summary>
public static class MusicSource
{
    /// <summary>Whether <paramref name="source"/> is an http or https link.</summary>
    public static bool IsLink(string source) =>
        Uri.TryCreate(source, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>
    /// Whether <paramref name="link"/> is a page that yt-dlp reads rather than a sound: its host is one of
    /// <paramref name="hosts"/> or under one of them (www.youtube.com under youtube.com), case aside.
    /// </summary>
    public static bool NeedsResolve(string link, IEnumerable<string> hosts)
    {
        if (!IsLink(link))
            return false;
        var host = new Uri(link).IdnHost;
        return hosts.Any(allowed =>
        {
            var name = allowed.Trim().TrimEnd('.');
            return name.Length > 0 && (host.Equals(name, StringComparison.OrdinalIgnoreCase)
                                       || host.EndsWith("." + name, StringComparison.OrdinalIgnoreCase));
        });
    }

    /// <summary>
    /// The full path of <paramref name="name"/> in <paramref name="folder"/>, or null when it leads out of the
    /// folder: an absolute path, "..", and so on. Whether the file is there is not checked.
    /// </summary>
    public static string? PathIn(string folder, string name)
    {
        if (string.IsNullOrWhiteSpace(name) || Path.IsPathRooted(name))
            return null;
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        var path = Path.GetFullPath(Path.Combine(root, name));
        return path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? path : null;
    }
}
