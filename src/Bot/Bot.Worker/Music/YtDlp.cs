using System.Diagnostics;
using System.Text;
using Bot.Core.Music;
using Microsoft.Extensions.Options;

namespace Bot.Worker.Music;

/// <summary>yt-dlp failed: the message is its last error line, fit for the chat.</summary>
sealed class YtDlpException(string message) : Exception(message);

/// <summary>
/// The yt-dlp program: what a link is (<see cref="InfoAsync"/>), and its sound as a stream (<see cref="Download"/>).
/// Both go through the proxy of the settings, so that the site sees one address for both.
/// </summary>
/// <remarks>
/// The link comes from the chat: it is passed as one argument after "--", never through a shell, so it cannot be
/// read as an option.
/// </remarks>
sealed class YtDlp(IOptions<MusicOptions> musicOptions, IHostEnvironment environment, ILogger<YtDlp> logger)
{
    YtDlpOptions Options => musicOptions.Value.YtDlp;

    /// <summary>The version of yt-dlp, or null when it does not run.</summary>
    public async Task<string?> VersionAsync()
    {
        try
        {
            using var process = Start(["--version"], binaryOutput: false);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(Options.TimeoutSeconds));
            var version = await process.StandardOutput.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            return process.ExitCode == 0 ? version.Trim() : null;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or OperationCanceledException)
        {
            logger.LogDebug(e, "yt-dlp --version failed");
            return null;
        }
    }

    /// <summary>The title, length and kind of <paramref name="link"/>, without downloading it.</summary>
    /// <exception cref="YtDlpException">yt-dlp failed, did not answer in time, or is not there.</exception>
    public async Task<YtDlpInfo> InfoAsync(string link, CancellationToken cancellationToken)
    {
        Process process;
        try
        {
            process = Start(["--skip-download", "--print", YtDlpInfo.PrintTemplate, .. Common(), "--", link],
                binaryOutput: false);
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            throw new YtDlpException($"yt-dlp: {e.Message}");
        }

        using (process)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(Options.TimeoutSeconds));
            var errors = process.StandardError.ReadToEndAsync(CancellationToken.None);
            try
            {
                var printed = await process.StandardOutput.ReadToEndAsync(timeout.Token);
                await process.WaitForExitAsync(timeout.Token);
                var error = await errors;
                if (process.ExitCode != 0)
                {
                    logger.LogWarning("yt-dlp failed on {Link} ({Code}): {Error}", link, process.ExitCode, error.Trim());
                    throw new YtDlpException(LastError(error) ?? $"yt-dlp exited with {process.ExitCode}");
                }
                return YtDlpInfo.Parse(printed) ?? throw new YtDlpException("yt-dlp: unexpected answer");
            }
            catch (OperationCanceledException)
            {
                Kill(process);
                if (cancellationToken.IsCancellationRequested)
                    throw;
                throw new YtDlpException($"yt-dlp did not answer in {Options.TimeoutSeconds} s");
            }
        }
    }

    /// <summary>
    /// Starts the download of the sound of <paramref name="link"/> into the standard output of the process returned:
    /// the caller reads it, and disposes the download once done, which stops yt-dlp if it still runs.
    /// </summary>
    /// <exception cref="YtDlpException">yt-dlp is not there.</exception>
    public YtDlpDownload Download(string link)
    {
        try
        {
            // webm/opus first: it decodes as it comes; another audio-only format otherwise
            var process = Start(["--quiet", "-f", "bestaudio[ext=webm]/bestaudio", "-o", "-", .. Common(), "--", link],
                binaryOutput: true);
            return new YtDlpDownload(process, link, logger);
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            throw new YtDlpException($"yt-dlp: {e.Message}");
        }
    }

    /// <summary>The arguments of every call on a link: one video, the proxy and the cookies of the settings.</summary>
    IEnumerable<string> Common()
    {
        yield return "--ignore-config";
        yield return "--no-playlist";
        yield return "--no-warnings";
        if (!string.IsNullOrWhiteSpace(Options.Proxy))
        {
            yield return "--proxy";
            yield return Options.Proxy;
        }
        if (!string.IsNullOrWhiteSpace(Options.CookiesFile))
        {
            yield return "--cookies";
            yield return Path.GetFullPath(Options.CookiesFile, environment.ContentRootPath);
        }
    }

    Process Start(IEnumerable<string> arguments, bool binaryOutput)
    {
        var info = new ProcessStartInfo(Options.Path)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardErrorEncoding = Encoding.UTF8
        };
        if (!binaryOutput)
            info.StandardOutputEncoding = Encoding.UTF8;
        // Titles in any language, whatever the locale of the container
        info.Environment["PYTHONIOENCODING"] = "utf-8";
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);
        return Process.Start(info) ?? throw new YtDlpException("yt-dlp did not start");
    }

    /// <summary>The last "ERROR:" line of yt-dlp, without the prefix, or null.</summary>
    internal static string? LastError(string errors) =>
        errors.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .LastOrDefault(line => line.StartsWith("ERROR:", StringComparison.Ordinal))?["ERROR:".Length..].Trim();

    internal static void Kill(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // Ended in between
        }
    }
}

/// <summary>A running download of yt-dlp: <see cref="Output"/> is the sound. Disposing it stops yt-dlp.</summary>
sealed class YtDlpDownload : IAsyncDisposable
{
    readonly Process _process;
    readonly Task<string> _errors;

    public YtDlpDownload(Process process, string link, ILogger logger)
    {
        _process = process;
        // Read all along, or yt-dlp would stop once the pipe of its errors is full
        _errors = process.StandardError.ReadToEndAsync().ContinueWith(task =>
        {
            var errors = task.IsCompletedSuccessfully ? task.Result.Trim() : "";
            if (errors.Length > 0)
                logger.LogWarning("yt-dlp while downloading {Link}: {Errors}", link, errors);
            return errors;
        }, TaskScheduler.Default);
    }

    public Stream Output => _process.StandardOutput.BaseStream;

    /// <summary>
    /// Why the download failed: the last error of yt-dlp, or null when it ended well or still runs after
    /// <paramref name="wait"/> (it may wait for its output to be read; disposing stops it).
    /// </summary>
    public async Task<string?> FailureAsync(TimeSpan wait)
    {
        try
        {
            await _process.WaitForExitAsync().WaitAsync(wait);
        }
        catch (TimeoutException)
        {
            return null;
        }
        var errors = await _errors;
        return _process.ExitCode == 0 ? null : YtDlp.LastError(errors) ?? $"yt-dlp exited with {_process.ExitCode}";
    }

    public async ValueTask DisposeAsync()
    {
        YtDlp.Kill(_process);
        try
        {
            await _process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (TimeoutException)
        {
        }
        _process.Dispose();
    }
}
