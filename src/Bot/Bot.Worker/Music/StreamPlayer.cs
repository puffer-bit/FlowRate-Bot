using System.Globalization;
using System.Runtime.InteropServices;
using Client.Application.Ports;
using Client.GStreamer.Loader;
using Gst;
using Gst.App;
using Stream = System.IO.Stream;
using Task = System.Threading.Tasks.Task;

namespace Bot.Worker.Music;

/// <summary>
/// Plays a stream of bytes, such as the output of yt-dlp, into a <see cref="PcmAudioInput"/>: what GStreamer decodes
/// (webm/opus, m4a, mp3), as it comes. <see cref="Client.GStreamer.Audio.AudioPlayer"/> plays files and URIs; this one
/// takes the bytes themselves, so that whatever downloads them (through a proxy, say) is the only one on the network.
/// </summary>
/// <remarks>
/// Held to real time by the buffer of the input: the decoder waits for room in it, the source waits for the decoder,
/// and the reading of the stream waits for the source, so the download goes only as fast as the music plays.
/// </remarks>
sealed partial class StreamPlayer(PcmAudioInput output, ILogger<StreamPlayer> logger)
{
    const string SourceName = "input";
    const string SinkName = "samples";
    const int ChunkBytes = 64 * 1024;

    static readonly string Description = string.Format(CultureInfo.InvariantCulture,
        "appsrc name=" + SourceName + " format=bytes block=true max-bytes=2097152 ! decodebin ! audioconvert ! " +
        "audioresample ! audio/x-raw,format=S16LE,rate={0},channels={{0}},layout=interleaved ! " +
        "appsink name=" + SinkName + " max-buffers=4 drop=false sync=false", PcmAudioInput.SampleRate);

    static readonly ClockTime PollTimeout = ClockTime.FromNanoseconds(100_000_000);

    /// <summary>
    /// Plays <paramref name="input"/> to its end, then returns; the input still holds the last moment of it.
    /// </summary>
    /// <param name="name">What it is, for the log.</param>
    /// <param name="volume">The gain, 1 keeps it as it is.</param>
    /// <exception cref="InvalidOperationException">GStreamer cannot be loaded, or could not decode the stream.</exception>
    public Task PlayAsync(Stream input, string name, double volume, CancellationToken cancellationToken)
    {
        // Loaded at the start of the music (MusicService.Prepare); a failure there is told here again
        if (!GStreamerRuntime.IsLoaded)
            throw new InvalidOperationException($"GStreamer is not loaded: {GStreamerRuntime.Failure}");
        // The pipeline is driven on a thread of its own: pulling and pushing wait on the decoder
        return Task.Factory.StartNew(() => Play(input, name, volume, cancellationToken), cancellationToken,
            TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    void Play(Stream input, string name, double volume, CancellationToken cancellationToken)
    {
        using var pipeline = (Pipeline)Global.ParseLaunch(string.Format(CultureInfo.InvariantCulture, Description,
            output.Channels));
        using var source = pipeline.GetByName(SourceName)
                           ?? throw new InvalidOperationException("The source of the player is missing");
        using var sink = pipeline.GetByName(SinkName)
                         ?? throw new InvalidOperationException("The sink of the player is missing");
        using var bus = pipeline.GetBus();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task? feeding = null;

        try
        {
            if (pipeline.SetState(State.Playing) == StateChangeReturn.Failure)
                throw new InvalidOperationException($"Cannot play {name}");
            LogStarted(name);
            feeding = Task.Run(() => FeedAsync(input, (AppSrc)source, stop.Token), CancellationToken.None);

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                using (var sample = ((AppSink)sink).TryPullSample(PollTimeout))
                {
                    if (sample != null)
                    {
                        Write(sample, volume, cancellationToken);
                        continue;
                    }
                }

                // No sample: the end, a failure, or a download that is slow to deliver
                using var message = bus.TimedPopFiltered(ClockTime.FromNanoseconds(0), MessageType.Eos | MessageType.Error);
                if (message?.Type == MessageType.Eos)
                {
                    LogFinished(name);
                    return;
                }
                if (message?.Type == MessageType.Error)
                {
                    var (error, debug) = message.ParseError();
                    LogFailed(name, error.Message, debug);
                    throw new InvalidOperationException(error.Message);
                }
            }
        }
        finally
        {
            stop.Cancel();
            // Stopping the pipeline also lets go of a push that waits for room in the source
            pipeline.SetState(State.Null);
            try
            {
                feeding?.Wait(TimeSpan.FromSeconds(5));
            }
            catch (AggregateException)
            {
                // Logged by the feeding itself
            }
        }
    }

    /// <summary>Hands the stream to the source as it comes, and its end once it ends.</summary>
    async Task FeedAsync(Stream input, AppSrc source, CancellationToken cancellationToken)
    {
        var chunk = new byte[ChunkBytes];
        try
        {
            int read;
            while ((read = await input.ReadAsync(chunk, cancellationToken)) > 0)
            {
                // Waits while the source is full; refused once the pipeline stops
                using var buffer = Gst.Buffer.NewMemdup(chunk.AsSpan(0, read));
                if (source.PushBuffer(buffer) != FlowReturn.Ok)
                    return;
            }
            source.EndOfStream();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
            // The download broke off: what came so far is played, then the track ends
            LogInputFailed(e.Message);
            source.EndOfStream();
        }
    }

    void Write(Sample sample, double volume, CancellationToken cancellationToken)
    {
        using var buffer = sample.GetBuffer();
        if (buffer == null)
            return;

        using var map = buffer.Map(MapFlags.Read);
        var samples = MemoryMarshal.Cast<byte, short>(map.Span).ToArray();
        if (volume != 1)
            for (var index = 0; index < samples.Length; index++)
                samples[index] = (short)Math.Clamp((int)(samples[index] * volume), short.MinValue, short.MaxValue);

        // On the thread of the player, which may wait: only the decoder waits with it
        output.WriteAsync(samples, cancellationToken).AsTask().GetAwaiter().GetResult();
    }

    [LoggerMessage(LogLevel.Information, "Music: streaming {Name}")]
    partial void LogStarted(string name);

    [LoggerMessage(LogLevel.Information, "Music: streamed {Name} to its end")]
    partial void LogFinished(string name);

    [LoggerMessage(LogLevel.Warning, "Music: cannot decode {Name}: {Message} ({Debug})")]
    partial void LogFailed(string name, string message, string? debug);

    [LoggerMessage(LogLevel.Warning, "Music: the stream broke off: {Message}")]
    partial void LogInputFailed(string message);
}
