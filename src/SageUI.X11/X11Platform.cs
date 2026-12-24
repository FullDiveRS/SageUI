using System.Runtime.InteropServices;
using SageUI;
using SageUI.Skia;

namespace SageUI.X11;

/// <summary>
/// SageUI's own desktop platform for Linux/X11: real native windows driven directly through
/// Xlib + GLX — no SDL, no third-party binding. This is the default windowing backend on Linux
/// (X11/XWayland); the SDL3 backend remains available via <c>.Sdl()</c> for other platforms.
/// Requires <c>libX11.so.6</c> (present on every desktop Linux) and — for GPU windows —
/// <c>libGL.so.1</c>. Software rendering works everywhere.
/// </summary>
public sealed class X11Platform : IPlatformBackend
{
    readonly List<X11Window> _windows = [];
    readonly X11Clipboard _clipboard;
    readonly HashSet<X11Window> _dirty = [];
    IntPtr _display;
    int _screen;
    ulong _root;
    bool _running;
    readonly bool _gpuRequested;

    internal IntPtr Display => _display;
    internal int Screen => _screen;
    internal ulong RootWindow => _root;
    internal ulong Utf8StringAtom { get; private set; }
    internal ulong WmProtocolsAtom { get; private set; }
    internal ulong WmDeleteWindowAtom { get; private set; }

    /// <summary>True when GLX visual selection succeeded (GPU rendering in use).</summary>
    public bool GpuActive { get; private set; }

    /// <summary>
    /// Creates the X11 platform. Throws <see cref="DllNotFoundException"/> when libX11 is
    /// missing, or <see cref="InvalidOperationException"/> when no display is reachable.
    /// </summary>
    /// <summary>Creates the X11 platform with software rendering (GPU via <c>new X11Platform(true)</c>).</summary>
    public X11Platform() : this(enableGpu: false) { }

    /// <summary>Creates the X11 platform, optionally with GPU-accelerated rendering (GLX).</summary>
    public X11Platform(bool enableGpu)
    {
        _gpuRequested = enableGpu;
        // Load the native libraries explicitly (and register the DllImport resolver) before the
        // first import — "X11" and "GL" cannot be dlopen'd by soname without this.
        if (!X11Native.TryLoadX11())
        {
            throw new DllNotFoundException(
                "SageUI's X11 backend could not load libX11. Install it with your package manager " +
                "(Debian/Ubuntu: sudo apt install libx11-6).");
        }
        var glLoaded = X11Native.TryLoadGl();
        _display = X11Native.XOpenDisplay(null);
        if (_display == IntPtr.Zero)
        {
            throw new InvalidOperationException(
                "X11Platform could not open the X display. Ensure DISPLAY is set and a display " +
                "server (X11 or XWayland) is reachable, or use the headless platform.");
        }
        _screen = X11Native.XDefaultScreen(_display);
        _root = X11Native.XRootWindow(_display, _screen);
        // X11Native.InstallErrorSuppression(); // TEMP-DIAG
        X11Native.XkbSetDetectableAutoRepeat(_display, true, out _);
        Utf8StringAtom = X11Native.XInternAtom(_display, "UTF8_STRING", false);
        WmProtocolsAtom = X11Native.XInternAtom(_display, "WM_PROTOCOLS", false);
        WmDeleteWindowAtom = X11Native.XInternAtom(_display, "WM_DELETE_WINDOW", false);

        // GPU probe: a GLX context must be creatable on the default visual (works with
        // llvmpipe/software GL and with hardware drivers exposing GLX on the default visual).
        if (_gpuRequested && glLoaded)
        {
            var probeContext = TryCreateContextOnDefaultVisual();
            if (probeContext != IntPtr.Zero)
            {
                GpuActive = true;
                X11Native.glXDestroyContext(_display, probeContext);
            }
        }

        _clipboard = new X11Clipboard(this);
    }

    /// <summary>Creates a GLX context on the default visual; IntPtr.Zero when unsupported.</summary>
    internal IntPtr TryCreateContextOnDefaultVisual()
    {
        if (X11Native.XMatchVisualInfo(_display, _screen,
                X11Native.XDefaultDepth(_display, _screen), X11Native.VISUAL_CLASS_TRUE_COLOR, out var info) == 0)
            return IntPtr.Zero;
        return X11Native.glXCreateContext(_display, ref info, IntPtr.Zero, true);
    }

    /// <inheritdoc />
    public string Name => GpuActive ? "X11 (GPU)" : "X11";

    /// <inheritdoc />
    public IClipboard Clipboard => _clipboard;

    /// <inheritdoc />
    public long NowMilliseconds => Environment.TickCount64;

    /// <inheritdoc />
    public IWindowBackend CreateWindow(WindowSpec spec)
    {
        var width = Math.Max(1, (int)spec.Width);
        var height = Math.Max(1, (int)spec.Height);

        int x = 0, y = 0;
        if (spec.Centered)
        {
            x = Math.Max(0, (X11Native.XDisplayWidth(_display, _screen) - width) / 2);
            y = Math.Max(0, (X11Native.XDisplayHeight(_display, _screen) - height) / 2);
        }

        // GPU and software windows share the same default visual; the GPU path adds a GLX
        // context (GLX-on-default-visual works with llvmpipe and hardware drivers).
        var window = X11Native.XCreateSimpleWindow(_display, _root, x, y, width, height, 0, 0, 0);
        X11Native.XSelectInput(_display, window, X11Native.EVENT_MASK);
        IntPtr glContext = IntPtr.Zero;

        if (_gpuRequested && GpuActive)
        {
            glContext = TryCreateContextOnDefaultVisual();
            if (glContext != IntPtr.Zero)
            {
                // Like SDL_GL_CreateContext, make the context current immediately — renderers
                // (Skia) capture the GL interface at construction time and need a live context.
                X11Native.glXMakeCurrent(_display, window, glContext);
            }
        }

        X11Native.SetWindowTitle(_display, window, Utf8StringAtom, spec.Title);

        // Size hints: minimum size and/or fixed size.
        if (spec.MinWidth > 0 || spec.MinHeight > 0)
        {
            X11Native.SetSizeHints(_display, window, (int)spec.MinWidth, (int)spec.MinHeight, null, null);
        }
        if (!spec.Resizable)
        {
            X11Native.SetSizeHints(_display, window, width, height, width, height);
        }

        // Announce the close protocol so the WM sends WM_DELETE_WINDOW.
        X11Native.XSetWMProtocols(_display, window, [WmDeleteWindowAtom], 1);

        if (!spec.Hidden) X11Native.XMapWindow(_display, window);
        X11Native.XFlush(_display);

        var backend = new X11Window(this, window, glContext, spec, new Size(width, height)) { GpuEnabled = glContext != IntPtr.Zero };
        _windows.Add(backend);
        MarkDirty(backend);
        return backend;
    }

    /// <inheritdoc />
    public void RunLoop(Action onFrame)
    {
        _running = true;
        var events = new byte[X11Native.XEVENT_SIZE];
        while (_running)
        {
            PumpEvents(events);
            onFrame();
            if (_dirty.Count == 0 && X11Native.XPending(_display) == 0)
                Thread.Sleep(8);
        }
    }

    internal void PumpEvents(byte[] events)
    {
        while (X11Native.XPending(_display) > 0)
        {
            X11Native.XNextEvent(_display, events);
            var type = X11EventDecoder.Type(events);
            var target = X11EventDecoder.Window(events);
            Console.Error.WriteLine($"[pump] type={type} window={target}");
            if (target == _clipboard.Window)
            {
                _clipboard.HandleEvent(events, type);
                continue;
            }
            var window = FindWindow(target);
            if (window == null) continue;
            switch (type)
            {
                case X11Native.X_Expose:
                    window.HandleExpose();
                    break;
                case X11Native.X_ConfigureNotify:
                    window.HandleConfigureNotify(events);
                    break;
                case X11Native.X_ClientMessage:
                    window.HandleClientMessage(events, WmDeleteWindowAtom);
                    break;
                case X11Native.X_KeyPress or X11Native.X_KeyRelease:
                    window.HandleKeyEvent(events, type == X11Native.X_KeyPress);
                    break;
                case X11Native.X_ButtonPress or X11Native.X_ButtonRelease:
                    window.HandleButtonEvent(events, type == X11Native.X_ButtonPress);
                    break;
                case X11Native.X_MotionNotify:
                    window.HandleMotionEvent(events);
                    break;
                case X11Native.X_FocusIn:
                    window.HandleExpose();
                    break;
            }
        }
    }

    X11Window? FindWindow(ulong id)
    {
        foreach (var w in _windows)
            if (w.XWindow == id) return w;
        return null;
    }

    internal void MarkDirty(X11Window window) => _dirty.Add(window);
    internal void ClearDirty(X11Window window) => _dirty.Remove(window);

    internal void RemoveWindow(X11Window window)
    {
        _windows.Remove(window);
        _dirty.Remove(window);
    }

    /// <inheritdoc />
    public void Quit() => _running = false;

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var w in _windows.ToList()) w.DisposeInternal();
        _windows.Clear();
        _dirty.Clear();
        _clipboard.Dispose();
        if (_display != IntPtr.Zero)
        {
            X11Native.XCloseDisplay(_display);
            _display = IntPtr.Zero;
        }
        GpuActive = false;
    }
}

/// <summary>
/// X11 clipboard through selections: SageUI's clipboard window owns the CLIPBOARD (and PRIMARY)
/// selection after <see cref="SetText"/> and answers SelectionRequest conversions (TARGETS,
/// UTF8_STRING, STRING, TEXT); <see cref="GetText"/> pulls from the current owner via
/// XConvertSelection. Incremental (INCR) transfers are not supported — copy sizes up to a few
/// hundred kilobytes work.
/// </summary>
internal sealed class X11Clipboard : IClipboard
{
    readonly X11Platform _platform;
    ulong _window;
    string _text = "";
    ulong _clipboardAtom;
    ulong _utf8Atom;
    ulong _stringAtom;
    ulong _textAtom;
    ulong _targetsAtom;
    ulong _dataAtom;

    internal X11Clipboard(X11Platform platform)
    {
        _platform = platform;
        var display = platform.Display;
        _window = X11Native.XCreateSimpleWindow(display, platform.RootWindow, -10, -10, 1, 1, 0, 0, 0);
        X11Native.XSelectInput(display, _window, 1L << 22); // PropertyChangeMask
        _clipboardAtom = X11Native.XInternAtom(display, "CLIPBOARD", false);
        _utf8Atom = X11Native.XInternAtom(display, "UTF8_STRING", false);
        _stringAtom = X11Native.XInternAtom(display, "STRING", false);
        _textAtom = X11Native.XInternAtom(display, "TEXT", false);
        _targetsAtom = X11Native.XInternAtom(display, "TARGETS", false);
        _dataAtom = X11Native.XInternAtom(display, "SAGEUI_CLIPBOARD_DATA", false);
    }

    internal ulong Window => _window;

    /// <inheritdoc />
    public string? GetText()
    {
        if (_window == 0) return null;
        var display = _platform.Display;
        var owner = X11Native.XGetSelectionOwner(display, _clipboardAtom);
        if (owner == _window) return _text;
        if (owner == 0) return "";

        // Ask the current owner for UTF8_STRING (falls back handled by the owner).
        var target = _utf8Atom != 0 ? _utf8Atom : _stringAtom;
        X11Native.XConvertSelection(display, _clipboardAtom, target, _dataAtom, _window, X11Native.CURRENT_TIME);
        X11Native.XFlush(display);

        var deadline = DateTime.UtcNow + TimeSpan.FromMilliseconds(300);
        var events = new byte[X11Native.XEVENT_SIZE];
        while (DateTime.UtcNow < deadline)
        {
            while (X11Native.XPending(display) > 0)
            {
                X11Native.XNextEvent(display, events);
                var type = X11EventDecoder.Type(events);
                if (type == X11Native.X_SelectionNotify && X11EventDecoder.Window(events) == _window)
                    return ReadSelectionData(events);
                // Leave other events queued for the main pump.
            }
            Thread.Sleep(2);
        }
        return _text.Length > 0 ? null : "";
    }

    string? ReadSelectionData(byte[] notifyEvent)
    {
        var display = _platform.Display;
        var property = X11EventDecoder.SelectionProperty(notifyEvent);
        if (property == 0) return null;
        var ok = X11Native.XGetWindowProperty(display, _window, property, 0, 1 << 16, true,
            X11Native.ANY_PROPERTY_TYPE, out _, out _, out var nItems, out _, out var data) == 0;
        if (!ok || data == IntPtr.Zero) return null;
        try
        {
            if (nItems <= 0) return "";
            var bytes = new byte[nItems];
            Marshal.Copy(data, bytes, 0, nItems);
            return System.Text.Encoding.UTF8.GetString(bytes);
        }
        finally
        {
            X11Native.XFree(data);
        }
    }

    /// <inheritdoc />
    public void SetText(string text)
    {
        _text = text;
        if (_window == 0) return;
        var display = _platform.Display;
        X11Native.XSetSelectionOwner(display, _clipboardAtom, _window, X11Native.CURRENT_TIME);
        X11Native.XSetSelectionOwner(display, X11Native.XInternAtom(display, "PRIMARY", false), _window, X11Native.CURRENT_TIME);
        X11Native.XFlush(display);
    }

    /// <inheritdoc />
    public bool HasText
    {
        get
        {
            if (_window == 0) return false;
            var owner = X11Native.XGetSelectionOwner(_platform.Display, _clipboardAtom);
            return owner == _window ? _text.Length > 0 : owner != 0;
        }
    }

    internal void HandleEvent(byte[] e, int type)
    {
        if (type == X11Native.X_SelectionRequest)
        {
            HandleSelectionRequest(e);
        }
        // SelectionClear: another window took the selection — our cache stays but ownership
        // is gone; nothing to do here.
    }

    void HandleSelectionRequest(byte[] request)
    {
        var display = _platform.Display;
        var requestor = X11EventDecoder.SelectionRequestor(request);
        var selection = X11EventDecoder.SelectionSelection(request);
        var target = X11EventDecoder.SelectionTarget(request);
        var property = X11EventDecoder.SelectionProperty(request);
        var time = X11EventDecoder.SelectionTime(request);
        if (property == 0) property = _dataAtom;

        bool handled;
        if (target == _targetsAtom)
        {
            // Property format 32: 4-byte atom ids.
            var atoms = new List<ulong> { _targetsAtom };
            if (_utf8Atom != 0) atoms.Add(_utf8Atom);
            if (_stringAtom != 0) atoms.Add(_stringAtom);
            if (_textAtom != 0) atoms.Add(_textAtom);
            var bytes = new byte[atoms.Count * 4];
            for (var i = 0; i < atoms.Count; i++)
                BitConverter.GetBytes((uint)atoms[i]).CopyTo(bytes, i * 4);
            handled = X11Native.XChangeProperty(display, requestor, property, 4 /* XA_ATOM */, 32,
                X11Native.PROP_MODE_REPLACE, bytes, atoms.Count) != 0;
        }
        else if (target == _utf8Atom || target == _stringAtom || target == _textAtom || target == _dataAtom)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes(_text);
            var type = target == _utf8Atom && _utf8Atom != 0 ? _utf8Atom : _stringAtom;
            handled = X11Native.XChangeProperty(display, requestor, property, type, 8,
                X11Native.PROP_MODE_REPLACE, bytes, bytes.Length) != 0;
        }
        else
        {
            handled = false;
        }

        // Reply with SelectionNotify.
        var notify = new byte[X11Native.XEVENT_SIZE];
        BitConverter.GetBytes(X11Native.X_SelectionNotify).CopyTo(notify, X11EventDecoder.OffType);
        BitConverter.GetBytes(requestor).CopyTo(notify, X11EventDecoder.OffWindow);
        BitConverter.GetBytes(selection).CopyTo(notify, X11EventDecoder.OffSelectionSelection);
        BitConverter.GetBytes(target).CopyTo(notify, X11EventDecoder.OffSelectionTarget);
        BitConverter.GetBytes(handled ? property : 0UL).CopyTo(notify, X11EventDecoder.OffSelectionProperty);
        BitConverter.GetBytes(time).CopyTo(notify, X11EventDecoder.OffSelectionTime);
        X11Native.XSendEvent(display, requestor, false, 0, notify);
        X11Native.XFlush(display);
    }

    internal void Dispose()
    {
        if (_window != 0)
        {
            X11Native.XDestroyWindow(_platform.Display, _window);
            _window = 0;
        }
    }
}
