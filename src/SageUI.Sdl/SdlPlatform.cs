using System.Runtime.InteropServices;
using SageUI;
using SageUI.Skia;

namespace SageUI.Sdl;

/// <summary>
/// SDL3 desktop platform: real windows on Windows, macOS and Linux. Uses software rendering
/// (Skia rasterizes into the SDL window surface), so it works everywhere without GPU drivers.
/// Requires the native SDL3 library (e.g. <c>sudo apt install libsdl3-0</c> on Debian/Ubuntu).
/// </summary>
public sealed class SdlPlatform : IPlatformBackend
{
    readonly List<SdlWindow> _windows = [];
    readonly SdlClipboard _clipboard = new();
    bool _initialized;
    bool _running;
    readonly bool _gpuRequested;

    /// <summary>True when GL contexts were successfully created (GPU rendering in use).</summary>
    public bool GpuActive { get; private set; }

    /// <summary>Creates the SDL platform. Throws <see cref="DllNotFoundException"/> when the native SDL3 library is missing.</summary>
    public SdlPlatform()
    {
        // Kept as an explicit parameterless constructor: Activator.CreateInstance does not
        // apply optional-parameter defaults, and backend assemblies are created by reflection.

        if (!SdlNative.TryLoadLibrary())
        {
            throw new DllNotFoundException(
                "The SDL3 native library could not be loaded. Install it with your package manager " +
                "(Debian/Ubuntu: sudo apt install libsdl3-0) or place SDL3.dll next to the executable.");
        }
    }

    /// <summary>
    /// Creates the SDL platform with GPU-accelerated presentation. A GL probe runs during
    /// initialization; when no GL stack is available, windows silently fall back to the
    /// software path (<see cref="GpuActive"/> reports the outcome).
    /// </summary>
    public SdlPlatform(bool enableGpu) : this()
    {
        _gpuRequested = enableGpu;
    }

    /// <inheritdoc />
    public string Name => GpuActive ? "SDL3 (GPU)" : "SDL3";

    /// <inheritdoc />
    public IClipboard Clipboard => _clipboard;

    /// <inheritdoc />
    public long NowMilliseconds => (long)SdlNative.SDL_GetTicks();

    /// <inheritdoc />
    public IWindowBackend CreateWindow(WindowSpec spec)
    {
        EnsureInitialized();
        ulong flags = 0;
        if (spec.Resizable) flags |= SdlNative.SDL_WINDOW_RESIZABLE;

        IntPtr Create(ulong extraFlags) =>
            SdlNative.SDL_CreateWindow(spec.Title,
                Math.Max(1, (int)spec.Width), Math.Max(1, (int)spec.Height), flags | extraFlags);

        var handle = IntPtr.Zero;
        var glContext = IntPtr.Zero;

        // GPU path: try an OpenGL window with a context; fall back to software on failure.
        if (_gpuRequested && GpuActive)
        {
            SdlNative.SetGlAttributes();
            handle = Create(SdlNative.SDL_WINDOW_OPENGL);
            if (handle != IntPtr.Zero)
            {
                glContext = SdlNative.SDL_GL_CreateContext(handle);
                if (glContext == IntPtr.Zero)
                {
                    SdlNative.SDL_DestroyWindow(handle);
                    handle = IntPtr.Zero;
                }
            }
        }

        if (handle == IntPtr.Zero)
        {
            // Plain software-surface window (visible by default in SDL3).
            handle = Create(0);
        }

        if (handle == IntPtr.Zero)
        {
            throw new InvalidOperationException(
                $"SDL_CreateWindow failed: {SdlNative.LastError()}. " +
                "On Linux a display server (X11 or Wayland) must be available, or run with the headless platform.");
        }

        if (spec.Centered)
            SdlNative.SDL_SetWindowPosition(handle, SdlNative.SDL_WINDOWPOS_CENTERED, SdlNative.SDL_WINDOWPOS_CENTERED);
        if (spec.MinWidth > 0 || spec.MinHeight > 0)
            SdlNative.SDL_SetWindowMinimumSize(handle, Math.Max(1, (int)spec.MinWidth), Math.Max(1, (int)spec.MinHeight));
        if (spec.Hidden) SdlNative.SDL_HideWindow(handle);
        // SDL3 scopes text input to a window; enable it for the lifetime of the window.
        SdlNative.SDL_StartTextInput(handle);
        var window = new SdlWindow(this, handle, spec, glContext);
        _windows.Add(window);
        return window;
    }

    void EnsureInitialized()
    {
        if (_initialized) return;
        // SDL3 SDL_Init returns true on success (including when already initialized).
        if (!SdlNative.SDL_Init(SdlNative.SDL_INIT_VIDEO))
        {
            throw new InvalidOperationException($"SDL_Init failed: {SdlNative.LastError()}");
        }
        _initialized = true;

        // GL probe: a 1×1 hidden OpenGL window proves (or disproves) context support.
        if (_gpuRequested && !GpuActive)
        {
            SdlNative.SetGlAttributes();
            var probe = SdlNative.SDL_CreateWindow("sageui-gl-probe", 1, 1,
                SdlNative.SDL_WINDOW_OPENGL | SdlNative.SDL_WINDOW_HIDDEN);
            if (probe != IntPtr.Zero)
            {
                var ctx = SdlNative.SDL_GL_CreateContext(probe);
                if (ctx != IntPtr.Zero)
                {
                    GpuActive = true;
                    SdlNative.SDL_GL_SetSwapInterval(1); // vsync
                    SdlNative.SDL_GL_DestroyContext(ctx);
                }
                SdlNative.SDL_DestroyWindow(probe);
            }
        }
    }

    /// <inheritdoc />
    public void RunLoop(Action onFrame)
    {
        _running = true;
        var events = new byte[SdlNative.EventSize];
        while (_running)
        {
            PumpEvents(events);
            onFrame();
            // Yield to the OS when idle; SDL windows redraw only when marked dirty.
            if (!_windows.Any(w => w.Dirty))
                SdlNative.SDL_Delay(8);
        }
    }

    internal void PumpEvents(byte[] events)
    {
        while (SdlNative.SDL_PollEvent(events))
        {
            var type = BitConverter.ToUInt32(events, 0);
            if (type == SdlNative.SDL_QUIT)
            {
                // Last window close triggers the standard path; without windows, quit.
                Quit();
                continue;
            }
            var windowId = BitConverter.ToUInt32(events, 16);
            var window = FindWindow(windowId);
            if (window == null) continue;
            switch (type)
            {
                case SdlNative.SDL_EVENT_WINDOW_RESIZED or SdlNative.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED:
                case SdlNative.SDL_EVENT_WINDOW_CLOSE_REQUESTED or SdlNative.SDL_EVENT_WINDOW_EXPOSED:
                case SdlNative.SDL_EVENT_WINDOW_RESTORED or SdlNative.SDL_EVENT_WINDOW_FOCUS_GAINED:
                    window.HandleWindowEvent(type);
                    break;
                case SdlNative.SDL_KEYDOWN or SdlNative.SDL_KEYUP:
                    window.HandleKeyEvent(events, type == SdlNative.SDL_KEYDOWN);
                    break;
                case SdlNative.SDL_TEXTINPUT:
                    window.HandleTextInput(events);
                    break;
                case SdlNative.SDL_MOUSEBUTTONDOWN or SdlNative.SDL_MOUSEBUTTONUP:
                    window.HandleMouseButton(events, type == SdlNative.SDL_MOUSEBUTTONDOWN);
                    break;
                case SdlNative.SDL_MOUSEMOTION:
                    window.HandleMouseMotion(events);
                    break;
                case SdlNative.SDL_MOUSEWHEEL:
                    window.HandleMouseWheel(events);
                    break;
            }
        }
    }

    SdlWindow? FindWindow(uint id)
    {
        foreach (var w in _windows)
            if (w.Id == id) return w;
        return null;
    }

    internal void RemoveWindow(SdlWindow window) => _windows.Remove(window);

    /// <inheritdoc />
    public void Quit() => _running = false;

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var w in _windows.ToList()) w.DisposeInternal();
        _windows.Clear();
        if (_gpuRequested) GpuActive = false;
        if (_initialized)
        {
            SdlNative.SDL_Quit();
            _initialized = false;
        }
    }
}

/// <summary>SDL3 clipboard.</summary>
internal sealed class SdlClipboard : IClipboard
{
    /// <inheritdoc />
    public string? GetText()
    {
        var ptr = SdlNative.SDL_GetClipboardText();
        if (ptr == IntPtr.Zero) return null;
        try
        {
            return Marshal.PtrToStringUTF8(ptr);
        }
        finally
        {
            SdlNative.SDL_free(ptr);
        }
    }

    /// <inheritdoc />
    public void SetText(string text) => SdlNative.SDL_SetClipboardText(text);

    /// <inheritdoc />
    public bool HasText => SdlNative.SDL_HasClipboardText();
}
