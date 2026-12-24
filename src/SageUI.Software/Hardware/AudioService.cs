using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace SageUI.Software.Hardware;

/// <summary>
/// A handle to an open audio **playback** stream. Samples are queued as interleaved PCM
/// (16-bit; stereo by default) and the SDL device consumes them asynchronously — the UI thread
/// never blocks on audio hardware. SDL3 binds a device to a stream; destroying the stream
/// closes the device.
/// </summary>
public sealed class AudioPlayback : IDisposable
{
    readonly IntPtr _stream;
    bool _closed;

    internal AudioPlayback(IntPtr stream, int frequency, int channels)
    {
        _stream = stream;
        Frequency = frequency;
        Channels = channels;
    }

    /// <summary>Sample rate in Hz of the stream (exactly the requested rate).</summary>
    public int Frequency { get; }
    /// <summary>Channel count of the stream (exactly the requested count).</summary>
    public int Channels { get; }
    /// <summary>True while the device is running (not paused).</summary>
    public bool IsPlaying { get; private set; }

    /// <summary>Number of samples still queued for playback (per channel).</summary>
    public long QueuedSampleCount => SdlHardwareNative.SDL_GetAudioStreamQueued(_stream) / (sizeof(short) * Channels);

    /// <summary>How many samples are still queued, expressed as playback duration.</summary>
    public TimeSpan QueuedDuration => TimeSpan.FromSeconds(QueuedSampleCount / (double)Math.Max(1, Frequency));

    /// <summary>
    /// Queues PCM samples (16-bit, interleaved, <see cref="Channels"/> channels). Samples are
    /// scaled by <paramref name="volume"/> (1.0 = unchanged) before queueing.
    /// </summary>
    public void Queue(short[] samples, double volume = 1.0)
    {
        ThrowIfClosed();
        if (samples.Length == 0) return;
        var bytes = new byte[samples.Length * sizeof(short)];
        if (volume >= 0.999 && volume <= 1.001)
        {
            Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
        }
        else
        {
            for (var i = 0; i < samples.Length; i++)
            {
                var v = Math.Clamp((int)Math.Round(samples[i] * volume), short.MinValue, short.MaxValue);
                BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(i * 2), (short)v);
            }
        }
        if (!SdlHardwareNative.SDL_PutAudioStreamData(_stream, bytes, bytes.Length))
            throw new HardwareUnavailableException($"SDL_PutAudioStreamData failed: {SdlHardwareNative.LastError()}");
    }

    /// <summary>Queues floating-point PCM in [-1, 1] (converted to 16-bit).</summary>
    public void Queue(float[] samples, double volume = 1.0)
    {
        var ints = new short[samples.Length];
        for (var i = 0; i < samples.Length; i++)
            ints[i] = (short)Math.Clamp(Math.Round(Math.Clamp(samples[i], -1f, 1f) * short.MaxValue * volume), short.MinValue, short.MaxValue);
        Queue(ints, 1.0);
    }

    /// <summary>Starts (or resumes) playback of the queued samples.</summary>
    public void Play()
    {
        ThrowIfClosed();
        SdlHardwareNative.SDL_ResumeAudioStreamDevice(_stream);
        IsPlaying = true;
    }

    /// <summary>Pauses playback (queued samples are kept).</summary>
    public void Pause()
    {
        ThrowIfClosed();
        SdlHardwareNative.SDL_PauseAudioStreamDevice(_stream);
        IsPlaying = false;
    }

    /// <summary>Drops all queued samples.</summary>
    public void Clear()
    {
        ThrowIfClosed();
        SdlHardwareNative.SDL_ClearAudioStream(_stream);
    }

    /// <summary>Blocks until all queued samples have been played (or the timeout elapses). True when fully drained.</summary>
    public bool Drain(TimeSpan timeout)
    {
        ThrowIfClosed();
        Play();
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (QueuedSampleCount == 0) return true;
            Thread.Sleep(20);
        }
        return QueuedSampleCount == 0;
    }

    void ThrowIfClosed()
    {
        if (_closed) throw new ObjectDisposedException(nameof(AudioPlayback));
    }

    /// <summary>Destroys the stream and closes the bound device.</summary>
    public void Dispose()
    {
        if (_closed) return;
        _closed = true;
        SdlHardwareNative.SDL_DestroyAudioStream(_stream);
    }
}

/// <summary>
/// A handle to an open audio **capture** (recording) stream. Call <see cref="Read"/> to pull
/// PCM samples that arrived since the last call.
/// </summary>
public sealed class AudioCapture : IDisposable
{
    readonly IntPtr _stream;
    bool _closed;

    internal AudioCapture(IntPtr stream, int frequency, int channels)
    {
        _stream = stream;
        Frequency = frequency;
        Channels = channels;
        // Capture devices open paused in SDL3; start recording right away.
        SdlHardwareNative.SDL_ResumeAudioStreamDevice(_stream);
    }

    /// <summary>Sample rate in Hz of the stream.</summary>
    public int Frequency { get; }
    /// <summary>Channel count of the stream.</summary>
    public int Channels { get; }

    /// <summary>Samples captured and not yet read.</summary>
    public long PendingSampleCount => SdlHardwareNative.SDL_GetAudioStreamAvailable(_stream) / (sizeof(short) * Channels);

    /// <summary>Reads up to <paramref name="buffer.Length"/> pending samples; returns however many arrived.</summary>
    public int Read(short[] buffer)
    {
        ThrowIfClosed();
        var available = SdlHardwareNative.SDL_GetAudioStreamAvailable(_stream);
        if (available <= 0) return 0;
        var maxBytes = Math.Min(buffer.Length * sizeof(short), available);
        maxBytes -= maxBytes % (sizeof(short) * Channels); // whole frames only
        if (maxBytes <= 0) return 0;
        var bytes = new byte[maxBytes];
        var read = SdlHardwareNative.SDL_GetAudioStreamData(_stream, bytes, maxBytes);
        var samples = read / sizeof(short);
        Buffer.BlockCopy(bytes, 0, buffer, 0, samples * sizeof(short));
        return samples;
    }

    void ThrowIfClosed()
    {
        if (_closed) throw new ObjectDisposedException(nameof(AudioCapture));
    }

    /// <summary>Destroys the stream and closes the bound device.</summary>
    public void Dispose()
    {
        if (_closed) return;
        _closed = true;
        SdlHardwareNative.SDL_DestroyAudioStream(_stream);
    }
}

/// <summary>
/// Direct audio-device access: enumerates playback/capture devices and opens them for PCM
/// streaming, plus a built-in tone generator for quick feedback sounds.
/// </summary>
public sealed class AudioService
{
    /// <summary>
    /// Makes sure the audio subsystem is initialized. SDL3 fails SDL_InitSubSystem(AUDIO) on
    /// machines without a sound stack (unlike SDL2), so we fall back to SDL's dummy driver via
    /// a hint override — audio code then behaves identically on desktops and CI hosts.
    /// </summary>
    static void EnsureAudioSubsystem()
    {
        Hardware.RequireAvailable();
        if (SdlHardwareNative.SDL_WasInit(SdlHardwareNative.SDL_INIT_AUDIO) != 0) return;
        if (SdlHardwareNative.SDL_InitSubSystem(SdlHardwareNative.SDL_INIT_AUDIO)) return;
        SdlHardwareNative.SDL_SetHintWithPriority(SdlHardwareNative.SDL_HINT_AUDIO_DRIVER, "dummy", SdlHardwareNative.SDL_HINT_OVERRIDE);
        SdlHardwareNative.SDL_QuitSubSystem(SdlHardwareNative.SDL_INIT_AUDIO);
        if (!SdlHardwareNative.SDL_InitSubSystem(SdlHardwareNative.SDL_INIT_AUDIO))
            throw new HardwareUnavailableException(
                $"No usable audio driver on this machine: {SdlHardwareNative.LastError()}");
    }

    /// <summary>Names of all audio playback (output) devices. Empty when the audio stack lists none (e.g. a dummy driver).</summary>
    public IReadOnlyList<string> EnumeratePlaybackDevices()
    {
        EnsureAudioSubsystem();
        var ids = SdlHardwareNative.ReadDeviceIds(
            SdlHardwareNative.SDL_GetAudioPlaybackDevices(out var count), count);
        var result = new List<string>(ids.Count);
        foreach (var id in ids)
        {
            var ptr = SdlHardwareNative.SDL_GetAudioDeviceName(id);
            result.Add(ptr != IntPtr.Zero ? Marshal.PtrToStringUTF8(ptr) : $"Playback device {id}");
        }
        return result;
    }

    /// <summary>Names of all audio capture (recording) devices.</summary>
    public IReadOnlyList<string> EnumerateCaptureDevices()
    {
        EnsureAudioSubsystem();
        var ids = SdlHardwareNative.ReadDeviceIds(
            SdlHardwareNative.SDL_GetAudioRecordingDevices(out var count), count);
        var result = new List<string>(ids.Count);
        foreach (var id in ids)
        {
            var ptr = SdlHardwareNative.SDL_GetAudioDeviceName(id);
            result.Add(ptr != IntPtr.Zero ? Marshal.PtrToStringUTF8(ptr) : $"Capture device {id}");
        }
        return result;
    }

    /// <summary>
    /// Opens the default playback device as a 16-bit PCM stream at the requested rate/channels.
    /// The stream keeps exactly the requested format (SDL converts to the device format).
    /// </summary>
    public AudioPlayback OpenPlayback(int frequency = 48000, int channels = 2)
    {
        EnsureAudioSubsystem();
        var stream = OpenStream(SdlHardwareNative.SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, frequency, channels);
        if (stream == IntPtr.Zero)
            throw new HardwareUnavailableException($"No audio playback device could be opened: {SdlHardwareNative.LastError()}");
        return new AudioPlayback(stream, frequency, channels);
    }

    /// <summary>
    /// Opens the default capture device as a 16-bit PCM recording stream at the requested
    /// rate/channels. Recording starts immediately.
    /// </summary>
    public AudioCapture OpenCapture(int frequency = 48000, int channels = 1)
    {
        EnsureAudioSubsystem();
        var stream = OpenStream(SdlHardwareNative.SDL_AUDIO_DEVICE_DEFAULT_RECORDING, frequency, channels);
        if (stream == IntPtr.Zero)
            throw new HardwareUnavailableException($"No audio capture device could be opened: {SdlHardwareNative.LastError()}");
        return new AudioCapture(stream, frequency, channels);
    }

    /// <summary>
    /// Opens a device stream; when no usable device exists on this machine (no sound stack),
    /// transparently falls back to SDL's dummy driver so code still runs on headless/CI hosts.
    /// </summary>
    static IntPtr OpenStream(uint deviceId, int frequency, int channels)
    {
        var desired = new SdlHardwareNative.SDL_AudioSpec
        {
            format = SdlHardwareNative.SDL_AUDIO_S16LE,
            channels = Math.Clamp(channels, 1, 8),
            freq = frequency,
        };
        var stream = SdlHardwareNative.SDL_OpenAudioDeviceStream(deviceId, in desired, IntPtr.Zero, IntPtr.Zero);
        if (stream != IntPtr.Zero) return stream;

        // Real devices unavailable (or SDL picked a driver without working hardware) — re-init
        // with the SDL dummy driver via a hint override. SDL reads hints in-process, unlike
        // environment variables set after process start.
        SdlHardwareNative.SDL_SetHintWithPriority(SdlHardwareNative.SDL_HINT_AUDIO_DRIVER, "dummy", SdlHardwareNative.SDL_HINT_OVERRIDE);
        SdlHardwareNative.SDL_QuitSubSystem(SdlHardwareNative.SDL_INIT_AUDIO);
        SdlHardwareNative.SDL_InitSubSystem(SdlHardwareNative.SDL_INIT_AUDIO);
        return SdlHardwareNative.SDL_OpenAudioDeviceStream(deviceId, in desired, IntPtr.Zero, IntPtr.Zero);
    }

    /// <summary>
    /// Convenience tone generator: plays a short sine wave through the default device.
    /// With <paramref name="wait"/> = true, blocks until the tone finishes (great for tests);
    /// otherwise the returned handle keeps playing and the caller disposes it.
    /// </summary>
    public AudioPlayback Beep(int frequencyHz = 440, int durationMs = 300, double volume = 0.35, bool wait = false)
    {
        var playback = OpenPlayback(48000, 2);
        const int rate = 48000;
        var total = durationMs * rate / 1000;
        var samples = new short[total * 2]; // stereo interleaved
        var fade = Math.Min(total / 10, rate / 100); // ~10 ms fade in/out to avoid clicks
        for (var i = 0; i < total; i++)
        {
            var env = Math.Min(1.0, Math.Min(i / (double)fade, (total - i) / (double)fade));
            var v = (short)Math.Clamp(Math.Round(Math.Sin(2 * Math.PI * frequencyHz * i / (double)rate) * short.MaxValue * volume * env), short.MinValue, short.MaxValue);
            samples[i * 2] = v;
            samples[i * 2 + 1] = v;
        }
        playback.Queue(samples);
        playback.Play();
        if (wait) { playback.Drain(TimeSpan.FromSeconds(durationMs / 1000.0 + 2)); playback.Dispose(); }
        return playback;
    }
}
