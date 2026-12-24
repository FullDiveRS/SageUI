using System.Runtime.InteropServices;
using System.Text;
using SageUI;
using SageUI.Skia;

namespace SageUI.Sdl;

/// <summary>An SDL3-backed window. Renders through Skia onto the GPU (OpenGL) when a GL context
/// was created for it, or onto the CPU (window surface) otherwise.</summary>
public sealed class SdlWindow : IWindowBackend
{
    readonly SdlPlatform _platform;
    readonly SdlRenderTarget _target;
    readonly SkiaRenderer _softwareFallback = new();
    IntPtr _handle;
    IntPtr _glContext;
    string _title = "";
    bool _visible = true;

    internal SdlWindow(SdlPlatform platform, IntPtr handle, WindowSpec spec, IntPtr glContext = default)
    {
        _platform = platform;
        _handle = handle;
        _glContext = glContext;
        Id = SdlNative.SDL_GetWindowID(handle);
        _target = new SdlRenderTarget(this);
        Title = spec.Title;
    }

    internal uint Id { get; }

    internal bool Dirty;

    internal IntPtr GetHandle() => _handle;

    /// <summary>The GL context bound to this window, or IntPtr.Zero on the software path.</summary>
    internal IntPtr GlContext => _glContext;

    /// <summary>True when this window renders on the GPU.</summary>
    public bool IsGpuWindow => _glContext != IntPtr.Zero;

    /// <inheritdoc />
    public Size ClientSize
    {
        get
        {
            if (SdlNative.SDL_GetWindowSize(_handle, out var w, out var h)) return new Size(w, h);
            return new Size(0, 0);
        }
    }

    /// <inheritdoc />
    public string Title
    {
        get => _title;
        set
        {
            _title = value;
            if (_handle != IntPtr.Zero) SdlNative.SDL_SetWindowTitle(_handle, value);
        }
    }

    /// <inheritdoc />
    public bool IsVisible
    {
        get => _visible;
        set
        {
            _visible = value;
            if (_handle == IntPtr.Zero) return;
            if (value) SdlNative.SDL_ShowWindow(_handle);
            else SdlNative.SDL_HideWindow(_handle);
        }
    }

    /// <inheritdoc />
    public IRenderTarget RenderTarget => _target;

    /// <inheritdoc />
    public event Action<Size>? Resized;
    /// <inheritdoc />
    public event Action? CloseRequested;
    /// <inheritdoc />
    public event Action<KeyEvent>? KeyDown;
    /// <inheritdoc />
    public event Action<KeyEvent>? KeyUp;
    /// <inheritdoc />
    public event Action<TextInputEventArgs>? TextInput;
    /// <inheritdoc />
    public event Action<MouseEvent>? MouseDown;
    /// <inheritdoc />
    public event Action<MouseEvent>? MouseUp;
    /// <inheritdoc />
    public event Action<MouseEvent>? MouseMove;
    /// <inheritdoc />
    public event Action<WheelEventArgs>? Wheel;

    /// <inheritdoc />
    public void Invalidate() => Dirty = true;

    internal void ClearDirty() => Dirty = false;

    // ── Event translation (called by the platform pump) ──────────────────────

    internal void HandleWindowEvent(uint type)
    {
        switch (type)
        {
            case SdlNative.SDL_EVENT_WINDOW_RESIZED:
            case SdlNative.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED:
                Resized?.Invoke(ClientSize);
                Dirty = true;
                break;
            case SdlNative.SDL_EVENT_WINDOW_CLOSE_REQUESTED:
                CloseRequested?.Invoke();
                break;
            case SdlNative.SDL_EVENT_WINDOW_EXPOSED:
            case SdlNative.SDL_EVENT_WINDOW_RESTORED:
            case SdlNative.SDL_EVENT_WINDOW_FOCUS_GAINED:
                Dirty = true;
                break;
        }
    }

    // SDL3 SDL_KeyboardEvent offsets within the 128-byte event union:
    // scancode@24, key(sym)@28, mod@32, down@36, repeat@37.
    internal void HandleKeyEvent(byte[] events, bool isDown)
    {
        var repeat = events[37] != 0;
        var sym = BitConverter.ToInt32(events, 28);
        var mod = BitConverter.ToUInt16(events, 32);
        var key = MapKey(sym);
        var args = new KeyEvent(key, MapModifiers(mod), "", repeat);
        if (isDown) KeyDown?.Invoke(args);
        else KeyUp?.Invoke(args);
        Dirty = true;
    }

    internal void HandleTextInput(byte[] events)
    {
        // SDL3: event.text.text is a `const char *` at offset 24, valid during dispatch.
        var textPtr = Marshal.ReadIntPtr(events, 24);
        if (textPtr == IntPtr.Zero) return;
        var text = Marshal.PtrToStringUTF8(textPtr) ?? "";
        if (text.Length == 0) return;
        TextInput?.Invoke(new TextInputEventArgs(text));
        Dirty = true;
    }

    // SDL3 SDL_MouseButtonEvent offsets: button@24, down@25, clicks@26, x@28 (float), y@32 (float).
    internal void HandleMouseButton(byte[] events, bool isDown)
    {
        var button = events[24];
        var x = BitConverter.ToSingle(events, 28);
        var y = BitConverter.ToSingle(events, 32);
        var args = new MouseEvent(new Point((int)x, (int)y), (MouseButton)button);
        if (isDown) MouseDown?.Invoke(args);
        else MouseUp?.Invoke(args);
        Dirty = true;
    }

    // SDL3 SDL_MouseMotionEvent offsets: state@24, x@28 (float), y@32 (float).
    internal void HandleMouseMotion(byte[] events)
    {
        var x = BitConverter.ToSingle(events, 28);
        var y = BitConverter.ToSingle(events, 32);
        MouseMove?.Invoke(new MouseEvent(new Point((int)x, (int)y), MouseButton.None));
        Dirty = true;
    }

    // SDL3 SDL_MouseWheelEvent offsets: x@24, y@28 (floats), integer_x@44, integer_y@48 (whole ticks).
    internal void HandleMouseWheel(byte[] events)
    {
        var x = BitConverter.ToInt32(events, 44);
        var y = BitConverter.ToInt32(events, 48);
        // SDL wheel Y is positive away from the user (content scrolls down); SageUI matches.
        var size = ClientSize;
        Wheel?.Invoke(new WheelEventArgs(new Point(size.Width / 2, size.Height / 2), x, y));
        Dirty = true;
    }

    static KeyModifiers MapModifiers(ushort mod)
    {
        var m = KeyModifiers.None;
        if ((mod & SdlNative.KMOD_SHIFT) != 0) m |= KeyModifiers.Shift;
        if ((mod & SdlNative.KMOD_CTRL) != 0) m |= KeyModifiers.Control;
        if ((mod & SdlNative.KMOD_ALT) != 0) m |= KeyModifiers.Alt;
        if ((mod & SdlNative.KMOD_GUI) != 0) m |= KeyModifiers.Meta;
        return m;
    }

    static Key MapKey(int sym)
    {
        // Printable ASCII: SDL reports lowercase for letters; normalize to uppercase keys.
        if (sym >= 'a' && sym <= 'z') return (Key)(sym - 32);
        if (sym >= 32 && sym <= 126) return (Key)sym;
        // Special keys: SDL keycodes for navigation/function keys match the SageUI Key enum.
        if ((sym & 0x40000000) != 0) return (Key)sym;
        if (sym == 13) return Key.Enter;
        if (sym == 9) return Key.Tab;
        if (sym == 8) return Key.Backspace;
        if (sym == 27) return Key.Escape;
        if (sym == 127) return Key.Delete;
        return Key.None;
    }

    // ── Lifetime ─────────────────────────────────────────────────────────────

    internal void DisposeInternal()
    {
        if (_handle != IntPtr.Zero)
        {
            SdlNative.SDL_StopTextInput(_handle);
        }
        if (_glContext != IntPtr.Zero)
        {
            SdlNative.SDL_GL_DestroyContext(_glContext);
            _glContext = IntPtr.Zero;
        }
        if (_handle != IntPtr.Zero)
        {
            SdlNative.SDL_DestroyWindow(_handle);
            _handle = IntPtr.Zero;
        }
    }

    /// <inheritdoc />
    public void Close()
    {
        DisposeInternal();
        _platform.RemoveWindow(this);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        DisposeInternal();
        _platform.RemoveWindow(this);
    }
}

/// <summary>
/// Render target that draws frames with Skia. Two paths:
/// <list type="bullet">
/// <item>GPU — the window has an OpenGL context and a <see cref="SkiaGpuRenderer"/> draws into the
/// default framebuffer; frames present via <c>SDL_GL_SwapWindow</c> (vsync).</item>
/// <item>Software — Skia rasterizes into the SDL window surface, then <c>SDL_BlitSurface</c> +
/// <c>SDL_UpdateWindowSurface</c> present it.</item>
/// </list>
/// A window created with a GL context must use the GPU path (SDL forbids window surfaces on GL
/// windows), so when no <see cref="SkiaGpuRenderer"/> is provided, this target keeps an internal
/// software renderer as fallback.
/// </summary>
internal sealed class SdlRenderTarget : IRenderTarget
{
    readonly SdlWindow _window;
    readonly IRenderer _gpuRenderer;
    readonly SkiaRenderer _softwareRenderer;
    IntPtr _srcSurface;

    internal SdlRenderTarget(SdlWindow window, IRenderer? gpuRenderer = null)
    {
        _window = window;
        _gpuRenderer = gpuRenderer ?? new SkiaGpuRenderer();
        _softwareRenderer = new SkiaRenderer();
    }

    /// <inheritdoc />
    public void Render(Size size, Action<ICanvas> draw)
    {
        if (_window.Dirty) _window.ClearDirty();

        if (_window.IsGpuWindow && _gpuRenderer is SkiaGpuRenderer gpu && gpu.IsAvailable)
        {
            RenderGpu(gpu, draw);
            return;
        }
        if (_window.IsGpuWindow && _gpuRenderer is SkiaGpuRenderer broken && !broken.IsAvailable)
        {
            // GL window but no GPU renderer: nothing else can present on a GL window.
            throw new InvalidOperationException(
                "The window was created with an OpenGL context, but no working GPU renderer was provided. " +
                "Ensure the GL stack is available or construct SdlPlatform without GPU support.");
        }
        RenderSoftware(draw);
    }

    void RenderGpu(SkiaGpuRenderer gpu, Action<ICanvas> draw)
    {
        var size = _window.ClientSize;
        SdlNative.SDL_GL_MakeCurrent(_window.GetHandle(), _window.GlContext);
        var canvas = gpu.BeginFrame(Math.Max(1, (int)size.Width), Math.Max(1, (int)size.Height));
        try
        {
            draw(canvas);
        }
        finally
        {
            gpu.EndFrame(); // submits to the GPU
            SdlNative.SDL_GL_SwapWindow(_window.GetHandle()); // present
        }
    }

    void RenderSoftware(Action<ICanvas> draw)
    {
        var surface = SdlNative.SDL_GetWindowSurface(_window.GetHandle());
        if (surface == IntPtr.Zero) return;

        // SDL3 SDL_Surface layout (64-bit): flags@0, format@4 (Uint32 enum), w@8, h@12,
        // pitch@16, pixels@24.
        var format = (uint)Marshal.ReadInt32(surface, 4);
        var w = Marshal.ReadInt32(surface, 8);
        var h = Marshal.ReadInt32(surface, 12);
        var pitch = Marshal.ReadInt32(surface, 16);
        var pixels = Marshal.ReadIntPtr(surface, 24);
        if (w <= 0 || h <= 0 || pixels == IntPtr.Zero) return;

        var pf = format == SdlNative.SDL_PIXELFORMAT_ARGB8888 ? PixelFormat.Argb8888 : PixelFormat.Bgra8888;

        var canvas = _softwareRenderer.BeginFrame(w, h, pixels, pitch, pf);
        try
        {
            draw(canvas);
        }
        finally
        {
            _softwareRenderer.EndFrame();
        }

        // Wrap our pixels as an SDL surface, blit onto the window surface and present.
        SdlNative.SDL_DestroySurface(_srcSurface);
        _srcSurface = SdlNative.SDL_CreateSurfaceFrom(w, h, format, pixels, pitch);
        if (_srcSurface != IntPtr.Zero)
            SdlNative.SDL_BlitSurface(_srcSurface, IntPtr.Zero, surface, IntPtr.Zero);
        SdlNative.SDL_UpdateWindowSurface(_window.GetHandle());
    }

    /// <inheritdoc />
    public IImage? Snapshot() => null; // SDL windows present directly; use the headless/software backends for snapshots

    /// <inheritdoc />
    public void Dispose()
    {
        if (_srcSurface != IntPtr.Zero)
        {
            SdlNative.SDL_DestroySurface(_srcSurface);
            _srcSurface = IntPtr.Zero;
        }
    }
}
