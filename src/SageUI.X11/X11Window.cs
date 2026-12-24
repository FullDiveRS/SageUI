using System.Runtime.InteropServices;
using SageUI;
using SageUI.Skia;

namespace SageUI.X11;

/// <summary>
/// SageUI's own native window: a real X11 window driven directly through Xlib (no SDL involved).
/// Renders through Skia onto the GPU (GLX/OpenGL) when a GL context was created for it, or onto
/// the CPU (XPutImage into the window) otherwise.
/// </summary>
public sealed class X11Window : IWindowBackend
{
    readonly X11Platform _platform;
    readonly X11RenderTarget _target;
    readonly SkiaRenderer _softwareFallback = new();
    ulong _window;
    IntPtr _glContext;
    string _title = "";
    bool _visible;
    Size _clientSize;
    readonly bool[] _keyIsDown = new bool[256];

    internal X11Window(X11Platform platform, ulong window, IntPtr glContext, WindowSpec spec, Size size)
    {
        _platform = platform;
        _window = window;
        _glContext = glContext;
        _clientSize = size;
        _visible = !spec.Hidden;
        _target = new X11RenderTarget(this);
        Title = spec.Title;
    }

    internal ulong XWindow => _window;

    internal IntPtr Display => _platform.Display;

    /// <summary>The GLX context bound to this window, or IntPtr.Zero on the software path.</summary>
    internal IntPtr GlContext => _glContext;

    /// <summary>True when this window renders on the GPU.</summary>
    public bool IsGpuWindow => _glContext != IntPtr.Zero;

    internal bool GpuEnabled { get; init; }

    /// <inheritdoc />
    public Size ClientSize => _clientSize;

    /// <inheritdoc />
    public string Title
    {
        get => _title;
        set
        {
            _title = value;
            if (_window != 0) X11Native.SetWindowTitle(Display, _window, _platform.Utf8StringAtom, value);
        }
    }

    /// <inheritdoc />
    public bool IsVisible
    {
        get => _visible;
        set
        {
            _visible = value;
            if (_window == 0) return;
            if (value) X11Native.XMapWindow(Display, _window);
            else X11Native.XUnmapWindow(Display, _window);
            X11Native.XFlush(Display);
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
    public void Invalidate() => MarkDirty();

    internal void MarkDirty() => _platform.MarkDirty(this);

    internal void ClearDirty() => _platform.ClearDirty(this);

    // ── Event translation (called by the platform pump) ──────────────────────

    internal void HandleExpose()
    {
        MarkDirty();
    }

    internal void HandleConfigureNotify(byte[] e)
    {
        var w = BitConverter.ToInt32(e, X11EventDecoder.OffConfigureWidth);
        var h = BitConverter.ToInt32(e, X11EventDecoder.OffConfigureHeight);
        if (w != _clientSize.Width || h != _clientSize.Height)
        {
            _clientSize = new Size(w, h);
            Resized?.Invoke(_clientSize);
        }
        MarkDirty();
    }

    internal void HandleClientMessage(byte[] e, ulong wmDeleteAtom)
    {
        if (X11EventDecoder.ClientMessageType(e) == _platform.WmProtocolsAtom
            && (ulong)X11EventDecoder.ClientMessageData0(e) == wmDeleteAtom)
        {
            CloseRequested?.Invoke();
        }
    }

    internal void HandleKeyEvent(byte[] e, bool isDown)
    {
        var keycode = X11EventDecoder.Keycode(e);
        var modifiers = X11EventDecoder.MapModifiers(X11EventDecoder.State(e));
        if (keycode is < 0 or >= 256) return;

        bool repeat;
        if (isDown)
        {
            repeat = _keyIsDown[keycode];
            _keyIsDown[keycode] = true;
        }
        else
        {
            repeat = false;
            _keyIsDown[keycode] = false;
        }

        var keysym = 0UL;
        var text = "";
        if (isDown)
        {
            var buffer = new byte[32];
            var len = X11Native.XLookupString(e, buffer, buffer.Length, out keysym, IntPtr.Zero);

            // Produce text for printable characters without Ctrl/Alt held. XLookupString
            // returns Latin-1 bytes for simple (non-IME) input; decode accordingly.
            if (len > 0 && (modifiers & (KeyModifiers.Control | KeyModifiers.Alt)) == 0)
            {
                var chars = new char[len];
                for (var i = 0; i < len; i++) chars[i] = (char)buffer[i];
                text = new string(chars);
            }
        }

        var args = new KeyEvent(X11Keysym.Map(keysym), modifiers, text, repeat);
        if (isDown) KeyDown?.Invoke(args);
        else KeyUp?.Invoke(args);

        if (isDown && text.Length > 0) TextInput?.Invoke(new TextInputEventArgs(text));
        if (isDown) MarkDirty();
    }

    internal void HandleButtonEvent(byte[] e, bool isDown)
    {
        var detail = X11EventDecoder.Keycode(e);
        var x = X11EventDecoder.X(e);
        var y = X11EventDecoder.Y(e);
        var delta = X11EventDecoder.WheelDelta(detail);
        if (delta is { } dy && isDown)
        {
            Wheel?.Invoke(new WheelEventArgs(new Point(x, y), 0, dy));
        }
        else if (delta == null)
        {
            var args = new MouseEvent(new Point(x, y), X11EventDecoder.MapButton(detail),
                X11EventDecoder.MapModifiers(X11EventDecoder.State(e)));
            if (isDown) MouseDown?.Invoke(args);
            else MouseUp?.Invoke(args);
        }
        MarkDirty();
    }

    internal void HandleMotionEvent(byte[] e)
    {
        var x = X11EventDecoder.X(e);
        var y = X11EventDecoder.Y(e);
        MouseMove?.Invoke(new MouseEvent(new Point(x, y), MouseButton.None,
            X11EventDecoder.MapModifiers(X11EventDecoder.State(e))));
        MarkDirty();
    }

    // ── Lifetime ─────────────────────────────────────────────────────────────

    internal void DisposeInternal()
    {
        if (_glContext != IntPtr.Zero)
        {
            X11Native.glXDestroyContext(Display, _glContext);
            _glContext = IntPtr.Zero;
        }
        if (_window != 0)
        {
            X11Native.XDestroyWindow(Display, _window);
            _window = 0;
        }
        _target.Dispose();
    }

    /// <inheritdoc />
    public void Close()
    {
        DisposeInternal();
        _platform.RemoveWindow(this);
    }

    /// <inheritdoc />
    public void Dispose() => Close();
}

/// <summary>
/// Render target for SageUI's native X11 windows. Two paths:
/// <list type="bullet">
/// <item>GPU — Skia draws into a GLX context; frames present via <c>glXSwapBuffers</c>.</item>
/// <item>Software — Skia rasterizes into a private buffer, then <c>XPutImage</c> blits it to the
/// window (ZPixmap, depth 24, byte order BGRA — Skia's Bgra8888 matches exactly).</item>
/// </list>
/// </summary>
internal sealed class X11RenderTarget : IRenderTarget
{
    readonly X11Window _window;
    readonly IRenderer _gpuRenderer;
    readonly SkiaRenderer _softwareRenderer;
    IntPtr _gc;
    IntPtr _pixels;
    int _pitch;
    Size _bufferSize;

    internal X11RenderTarget(X11Window window)
    {
        _window = window;
        _gpuRenderer = new SkiaGpuRenderer();
        _softwareRenderer = new SkiaRenderer();
    }

    /// <inheritdoc />
    public void Render(Size size, Action<ICanvas> draw)
    {
        _window.ClearDirty();

        if (_window.IsGpuWindow && _gpuRenderer is SkiaGpuRenderer gpu && gpu.IsAvailable)
        {
            RenderGpu(gpu, draw);
            return;
        }
        RenderSoftware(size, draw);
    }

    void RenderGpu(SkiaGpuRenderer gpu, Action<ICanvas> draw)
    {
        var size = _window.ClientSize;
        if (X11Native.glXMakeCurrent(_window.Display, _window.XWindow, _window.GlContext) != 1)
        {
            throw new InvalidOperationException("glXMakeCurrent failed for the X11 GPU window.");
        }
        var canvas = gpu.BeginFrame(Math.Max(1, (int)size.Width), Math.Max(1, (int)size.Height));
        try
        {
            draw(canvas);
        }
        finally
        {
            gpu.EndFrame(); // submits to the GPU
            X11Native.glXSwapBuffers(_window.Display, _window.XWindow); // present
        }
    }

    void RenderSoftware(Size size, Action<ICanvas> draw)
    {
        var w = Math.Max(1, (int)size.Width);
        var h = Math.Max(1, (int)size.Height);

        // XImage ZPixmap, depth 24, 32-bit scanline padding → 4 bytes/pixel, memory order
        // B,G,R,X → Skia's Bgra8888.
        _pitch = ((w * 4 + 31) / 32) * 32;
        var bytes = _pitch * h;
        if (_pixels == IntPtr.Zero || _bufferSize.Width != w || _bufferSize.Height != h)
        {
            if (_pixels != IntPtr.Zero) Marshal.FreeHGlobal(_pixels);
            _pixels = Marshal.AllocHGlobal(bytes);
            _bufferSize = new Size(w, h);
        }

        var canvas = _softwareRenderer.BeginFrame(w, h, _pixels, _pitch, PixelFormat.Bgra8888);
        try
        {
            draw(canvas);
        }
        finally
        {
            _softwareRenderer.EndFrame();
        }

        if (_gc == IntPtr.Zero)
            _gc = X11Native.XCreateGC(_window.Display, _window.XWindow, 0, IntPtr.Zero);

        // XCreateImage references our buffer (no copy); detach the pointer before destroying so
        // XDestroyImage never frees managed memory.
        var image = X11Native.XCreateImage(_window.Display, X11Native.XDefaultVisual(_window.Display, X11Native.XDefaultScreen(_window.Display)),
            X11Native.XDefaultDepth(_window.Display, X11Native.XDefaultScreen(_window.Display)), X11Native.Z_PIXMAP,
            0, _pixels, w, h, 32, _pitch);
        if (image != IntPtr.Zero)
        {
            X11Native.XPutImage(_window.Display, _window.XWindow, _gc, image, 0, 0, 0, 0, w, h);
            Marshal.WriteIntPtr(image, 16, IntPtr.Zero); // XImage.data field
            X11Native.XDestroyImage(image);
        }
        X11Native.XFlush(_window.Display);
    }

    /// <inheritdoc />
    public IImage? Snapshot() => null; // X11 windows present directly; use headless/software backends for snapshots

    /// <inheritdoc />
    public void Dispose()
    {
        if (_pixels != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(_pixels);
            _pixels = IntPtr.Zero;
        }
        if (_gc != IntPtr.Zero)
        {
            X11Native.XFreeGC(_window.Display, _gc);
            _gc = IntPtr.Zero;
        }
    }
}
