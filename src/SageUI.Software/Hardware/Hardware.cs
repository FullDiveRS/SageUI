namespace SageUI.Software.Hardware;

/// <summary>Hardware subsystems the hardware layer can initialize.</summary>
[Flags]
public enum HardwareSubsystems
{
    /// <summary>Nothing initialized.</summary>
    None = 0,
    /// <summary>Display server access (displays, GPU identification, window-backed input).</summary>
    Video = 1,
    /// <summary>Audio playback and capture devices.</summary>
    Audio = 2,
    /// <summary>Keyboard, mouse and game controllers.</summary>
    Input = 4,
    /// <summary>All supported subsystems.</summary>
    All = Video | Audio | Input,
}

/// <summary>
/// The SageUI hardware access layer: **direct access to the graphics, audio and input devices**
/// behind the UI. Built on SDL3, loaded dynamically, initialized opt-in — software rendering and
/// off-screen rendering keep working with zero native dependencies, and every API degrades
/// gracefully (with <see cref="HardwareUnavailableException"/> on use) when a device stack is absent.
///
/// Typical uses: sound in SageUI apps, gamepad support, custom kiosk/fullscreen tooling, hardware
/// diagnostics and capability reports.
/// </summary>
public static class Hardware
{
    static readonly object _gate = new();
    static HardwareSubsystems _initialized;

    static AudioService? _audio;
    static GraphicsService? _graphics;
    static InputService? _input;

    /// <summary>True when the SDL3 native library is loadable (hardware APIs are usable).</summary>
    public static bool IsAvailable => SdlHardwareNative.Loaded;

    /// <summary>Audio device access: playback, capture, device enumeration and tone generation.</summary>
    public static AudioService Audio => _audio ??= new AudioService();

    /// <summary>Graphics device access: display enumeration and GPU identification.</summary>
    public static GraphicsService Graphics => _graphics ??= new GraphicsService();

    /// <summary>Input device access: keyboard, mouse and game controllers, polled directly.</summary>
    public static InputService Input => _input ??= new InputService();

    /// <summary>Subsystems initialized by the last successful <see cref="Initialize"/> call.</summary>
    public static HardwareSubsystems Initialized => _initialized;

    /// <summary>
    /// Initializes the requested subsystems (idempotent and refcounted through SDL). Returns the
    /// set that actually initialized; subsystems that fail (no display server, no audio stack)
    /// are simply missing from the result and their APIs report themselves unavailable.
    /// </summary>
    public static HardwareSubsystems Initialize(HardwareSubsystems subsystems = HardwareSubsystems.All)
    {
        if (!IsAvailable) return HardwareSubsystems.None;
        lock (_gate)
        {
            var done = HardwareSubsystems.None;
            if (subsystems.HasFlag(HardwareSubsystems.Video))
            {
                if (SdlHardwareNative.SDL_InitSubSystem(SdlHardwareNative.SDL_INIT_VIDEO) ||
                    SdlHardwareNative.SDL_WasInit(SdlHardwareNative.SDL_INIT_VIDEO) != 0)
                    done |= HardwareSubsystems.Video;
            }
            if (subsystems.HasFlag(HardwareSubsystems.Audio))
            {
                if (SdlHardwareNative.SDL_InitSubSystem(SdlHardwareNative.SDL_INIT_AUDIO) ||
                    SdlHardwareNative.SDL_WasInit(SdlHardwareNative.SDL_INIT_AUDIO) != 0)
                    done |= HardwareSubsystems.Audio;
            }
            if (subsystems.HasFlag(HardwareSubsystems.Input))
            {
                // Input is backed by video (mouse/keyboard state) and the gamepad subsystem.
                var ok = SdlHardwareNative.SDL_InitSubSystem(SdlHardwareNative.SDL_INIT_GAMEPAD) ||
                         SdlHardwareNative.SDL_WasInit(SdlHardwareNative.SDL_INIT_GAMEPAD) != 0;
                if (!done.HasFlag(HardwareSubsystems.Video))
                {
                    ok |= SdlHardwareNative.SDL_InitSubSystem(SdlHardwareNative.SDL_INIT_VIDEO);
                    if (ok) done |= HardwareSubsystems.Video;
                }
                if (ok) done |= HardwareSubsystems.Input;
            }
            _initialized |= done;
            return done;
        }
    }

    /// <summary>Releases the requested subsystems (called automatically by <see cref="Shutdown"/>.</summary>
    public static void Shutdown()
    {
        lock (_gate)
        {
            _input?.CloseControllers();
            if (_initialized.HasFlag(HardwareSubsystems.Video)) SdlHardwareNative.SDL_QuitSubSystem(SdlHardwareNative.SDL_INIT_VIDEO);
            if (_initialized.HasFlag(HardwareSubsystems.Audio)) SdlHardwareNative.SDL_QuitSubSystem(SdlHardwareNative.SDL_INIT_AUDIO);
            if (_initialized.HasFlag(HardwareSubsystems.Input)) SdlHardwareNative.SDL_QuitSubSystem(SdlHardwareNative.SDL_INIT_GAMEPAD);
            _initialized = HardwareSubsystems.None;
        }
    }

    /// <summary>Throws a descriptive <see cref="HardwareUnavailableException"/> when SDL3 is missing.</summary>
    internal static void RequireAvailable()
    {
        if (!IsAvailable)
            throw new HardwareUnavailableException(
                "SageUI hardware access requires the SDL3 native library, which could not be loaded on this machine. " +
                "Install it with your package manager (Debian/Ubuntu: sudo apt install libsdl3-0).");
    }

    /// <summary>Throws when the given subsystem was not initialized successfully.</summary>
    internal static void RequireSubsystem(HardwareSubsystems subsystem, string what)
    {
        RequireAvailable();
        if (!_initialized.HasFlag(subsystem))
            throw new HardwareUnavailableException(
                $"The {subsystem} subsystem is not initialized, so {what} is unavailable. Call Hardware.Initialize() first.");
    }

    /// <summary>Builds a human-readable capability report (for diagnostics and demo panels).</summary>
    public static string Describe()
    {
        var lines = new List<string>();
        if (!IsAvailable)
        {
            lines.Add("✗ SDL2 not available — hardware access disabled (software rendering unaffected).");
            return string.Join("\n", lines);
        }

        try
        {
            var displays = Graphics.EnumerateDisplays();
            var gpu = Graphics.QueryGpu();
            if (displays.Count > 0)
            {
                var d = displays[0];
                lines.Add($"✓ Graphics: {displays.Count} display(s), primary {d.Bounds.Width}×{d.Bounds.Height} @ {(int)d.Dpi} dpi" +
                          (gpu != null ? $", GPU: {gpu.Renderer}" : ", GPU: n/a"));
            }
            else
            {
                lines.Add("✗ Graphics: no display server (headless) — windows/GPU unavailable");
            }
        }
        catch (Exception ex) { lines.Add($"✗ Graphics: {ex.Message}"); }

        try
        {
            var playback = Audio.EnumeratePlaybackDevices();
            var capture = Audio.EnumerateCaptureDevices();
            var probe = Audio.OpenPlayback(48000, 2);
            probe.Dispose();
            lines.Add($"✓ Audio: {playback.Count} playback / {capture.Count} capture device(s) listed, device open OK");
        }
        catch (Exception ex) { lines.Add($"✗ Audio: {ex.Message}"); }

        try
        {
            Input.Poll();
            lines.Add($"✓ Input: keyboard + mouse OK, {Input.Controllers.Count} game controller(s)");
        }
        catch (Exception ex) { lines.Add($"✗ Input: {ex.Message}"); }

        return string.Join("\n", lines);
    }
}
