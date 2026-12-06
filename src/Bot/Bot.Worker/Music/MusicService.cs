using Bot.Core.Music;
using Bot.Localization;
using Client.Application.Coordinator;
using Client.Application.Ports;
using Client.Application.Sessions.Hybrid;
using Client.Core.Sessions.Hybrid;
using Client.GStreamer.Audio;
using Client.GStreamer.Loader;
using Client.Hybrid;
using Microsoft.Extensions.Options;

namespace Bot.Worker.Music;

/// <summary>
/// /play and /stop: joins the voice channel of whoever asked and plays a file of the music folder or a link there,
/// decoded by GStreamer into the PCM voice of the bot. One track at a time in one channel; the next /play replaces
/// it, and moves the bot when it comes from another channel. The bot leaves once the track ends or on /stop.
/// </summary>
sealed class MusicService(
    HybridSessions hybridSessions,
    IOptions<MusicOptions> musicOptions,
    IHostEnvironment environment,
    Texts texts,
    ILogger<AudioPlayer> playerLogger,
    ILogger<MusicService> logger) : IAsyncDisposable
{
    readonly SemaphoreSlim _gate = new(1, 1);
    readonly PcmAudioInput _sound = new();
    AudioPlayer? _player;
    HybridSessionConnection? _voice;
    CancellationTokenSource? _track;

    MusicOptions Options => musicOptions.Value;
    string Folder => Path.GetFullPath(Options.Directory, environment.ContentRootPath);

    /// <summary>Loads GStreamer and libwebrtc at the start, so that a bot that cannot play learns it now.</summary>
    public void Prepare()
    {
        if (!Options.Enabled)
            return;
        if (!GStreamerRuntime.Load(logger, Options.UseInstalledGStreamer))
            logger.LogError("Music: GStreamer is not loaded, /play will fail: {Failure}", GStreamerRuntime.Failure);
        try
        {
            hybridSessions.LoadMedia();
        }
        catch (InvalidOperationException e)
        {
            logger.LogError("Music: voice channels are not available, /play will fail: {Reason}", e.Message);
        }
        logger.LogInformation("Music on, files from {Folder}, links {Links}", Folder,
            Options.AllowLinks ? "allowed" : "refused");
    }

    /// <summary>Carries out a music command of <paramref name="userId"/>.</summary>
    /// <param name="say">Writes in the chat of the command, for what happens later: the end of the track, a failure.</param>
    /// <returns>The reply to the command.</returns>
    public async Task<string> HandleAsync(ICoordinatorSession coordinator, int userId, MusicCommand command,
        Func<string, Task> say)
    {
        if (!Options.Enabled)
            return texts.Get("music.off");

        await _gate.WaitAsync();
        try
        {
            return command switch
            {
                { Action: MusicAction.Stop } => await StopAsync(),
                { Source: null } => ListFiles(),
                _ => await PlayAsync(coordinator, userId, command.Source, say)
            };
        }
        finally
        {
            _gate.Release();
        }
    }

    string ListFiles()
    {
        var folder = Folder;
        var files = System.IO.Directory.Exists(folder)
            ? System.IO.Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(folder, path))
                .Where(name => !name.StartsWith('.'))
                .Order(StringComparer.OrdinalIgnoreCase)
                .Take(50)
                .ToList()
            : [];
        return files.Count == 0
            ? texts.Get("music.empty")
            : texts.Format("music.files", ("files", string.Join('\n', files)));
    }

    async Task<string> PlayAsync(ICoordinatorSession coordinator, int userId, string name, Func<string, Task> say)
    {
        string source;
        if (MusicSource.IsLink(name))
        {
            if (!Options.AllowLinks)
                return texts.Get("music.linksOff");
            source = name;
        }
        else if (MusicSource.PathIn(Folder, name) is { } path && File.Exists(path))
            source = path;
        else
            return texts.Format("music.notFound", ("name", name));

        if (await FindVoiceChannelAsync(coordinator, userId) is not { } channel)
            return texts.Get("music.notInVoice");

        if (_voice is { } voice && (voice.IsClosed || voice.Model.Id != channel.Id))
            await LeaveAsync();

        if (_voice == null)
        {
            try
            {
                var joined = await hybridSessions.JoinAsync(coordinator, channel);
                var started = await joined.StartVoiceAsync(_sound);
                if (!started.IsSuccess)
                {
                    await joined.LeaveAsync();
                    return texts.Format("music.joinFailed", ("session", channel.Name), ("error", started.ToString()));
                }
                joined.Closed += closed => OnClosed(joined, closed);
                _voice = joined;
                logger.LogInformation("Music: joined {Session} ({Id})", channel.Name, channel.Id);
            }
            catch (Exception e) when (e is HybridSessionJoinException or InvalidOperationException)
            {
                logger.LogWarning(e, "Music: cannot join {Session}", channel.Name);
                return texts.Format("music.joinFailed", ("session", channel.Name), ("error", e.Message));
            }
        }

        _track?.Cancel();
        var track = _track = new CancellationTokenSource();
        _player ??= new AudioPlayer(_sound, playerLogger);
        _player.Volume = Options.Volume;
        _ = PlayTrackAsync(source, name, track, say);
        return texts.Format("music.playing", ("name", name), ("session", channel.Name));
    }

    /// <summary>The voice channel <paramref name="userId"/> is in now, or null.</summary>
    async Task<HybridSessionModel?> FindVoiceChannelAsync(ICoordinatorSession coordinator, int userId)
    {
        foreach (var channel in await HybridSessions.ListAsync(coordinator))
        {
            var (result, peers) = await coordinator.GetAllHybridSessionPeers(channel.Id);
            if (!result.IsSuccess)
                logger.LogDebug("Music: the peers of {Session} did not load: {Error}", channel.Id, result);
            else if (peers?.Values.Any(peer => peer.UserId == userId) == true)
                return channel;
        }
        return null;
    }

    /// <summary>Plays the track to its end, then leaves the channel unless another track came in between.</summary>
    async Task PlayTrackAsync(string source, string name, CancellationTokenSource track, Func<string, Task> say)
    {
        try
        {
            await _player!.PlayAsync(source, track.Token);
            // The input still holds the last moment of the track
            while (_sound.Buffered > TimeSpan.Zero && !track.IsCancellationRequested)
                await Task.Delay(50, track.Token);
            logger.LogInformation("Music: {Name} ended", name);
            await say(texts.Format("music.finished", ("name", name)));
        }
        catch (OperationCanceledException) when (track.IsCancellationRequested)
        {
            return;
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Music: cannot play {Name}", name);
            await SayQuietlyAsync(say, texts.Format("music.failed", ("name", name), ("error", e.Message)));
        }

        await _gate.WaitAsync();
        try
        {
            if (_track == track)
            {
                _track = null;
                await LeaveAsync();
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    async Task SayQuietlyAsync(Func<string, Task> say, string text)
    {
        try
        {
            await say(text);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Music: the message to the chat failed");
        }
    }

    async Task<string> StopAsync()
    {
        if (_voice == null && _track == null)
            return texts.Get("music.notPlaying");
        await LeaveAsync();
        return texts.Get("music.stopped");
    }

    /// <summary>Stops the track and leaves the channel.</summary>
    async Task LeaveAsync()
    {
        _track?.Cancel();
        _track = null;
        _player?.Stop();
        _sound.Clear();

        if (Interlocked.Exchange(ref _voice, null) is { } voice)
        {
            try
            {
                await voice.LeaveAsync();
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "Music: leaving the voice channel failed");
            }
        }
    }

    /// <summary>Kicked, moved, the channel deleted: the music stops there.</summary>
    void OnClosed(HybridSessionConnection voice, HybridSessionClosed closed)
    {
        logger.LogInformation("Music: out of the voice channel: {Reason}", closed.Reason);
        if (Interlocked.CompareExchange(ref _voice, null, voice) == voice)
        {
            _track?.Cancel();
            _player?.Stop();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await LeaveAsync();
        _player?.Dispose();
    }
}
