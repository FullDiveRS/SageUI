using System.Runtime.InteropServices;

namespace SageUI.X11;

/// <summary>
/// Hand-written Xlib + GLX interop: SageUI's own windowing backend for Linux/X11, with no SDL
/// dependency. A small P/Invoke surface against <c>libX11.so.6</c> (windowing, input, clipboard
/// selections) and <c>libGL.so.1</c> (GLX contexts for GPU rendering), plus pure-C# event decoding
/// helpers (<see cref="X11EventDecoder"/>, <see cref="X11Keysym"/>) that are unit-testable headless.
/// </summary>
internal static class X11Native
{
    internal const string X11LibraryName = "X11";   // libX11.so.6 via dlopen name "X11"
    internal const string GlLibraryName = "GL";     // libGL.so.1 (GLX included)
    static IntPtr _x11Handle;
    static IntPtr _glHandle;
    static bool _resolverSet;

    /// <summary>True when libX11 (or the platform equivalent) is loadable.</summary>
    internal static bool TryLoadX11()
    {
        RegisterResolver();
        if (_x11Handle != IntPtr.Zero) return true;
        foreach (var candidate in X11Candidates())
        {
            if (NativeLibrary.TryLoad(candidate, out _x11Handle)) return true;
        }
        return false;
    }

    /// <summary>True when libGL (or the platform equivalent) is loadable.</summary>
    internal static bool TryLoadGl()
    {
        RegisterResolver();
        if (_glHandle != IntPtr.Zero) return true;
        foreach (var candidate in GlCandidates())
        {
            if (NativeLibrary.TryLoad(candidate, out _glHandle)) return true;
        }
        return false;
    }

    static IEnumerable<string> X11Candidates()
    {
        if (OperatingSystem.IsWindows()) { yield return "libX11.dll"; yield break; }
        if (OperatingSystem.IsMacOS())
        {
            yield return "libX11.dylib";
            yield return "/opt/X11/lib/libX11.dylib";
            yield break;
        }
        yield return "libX11.so.6";
        yield return "libX11.so";
        yield return "X11";
    }

    static void RegisterResolver()
    {
        if (_resolverSet) return;
        _resolverSet = true;
        NativeLibrary.SetDllImportResolver(typeof(X11Native).Assembly, (name, _, _) =>
        {
            if (name == X11LibraryName && _x11Handle != IntPtr.Zero) return _x11Handle;
            if (name == GlLibraryName && _glHandle != IntPtr.Zero) return _glHandle;
            foreach (var candidate in name == X11LibraryName ? X11Candidates() : GlCandidates())
            {
                if (name == X11LibraryName && NativeLibrary.TryLoad(candidate, out _x11Handle)) return _x11Handle;
                if (name == GlLibraryName && NativeLibrary.TryLoad(candidate, out _glHandle)) return _glHandle;
            }
            return IntPtr.Zero;
        });
    }

    static IEnumerable<string> GlCandidates()
    {
        if (OperatingSystem.IsWindows()) { yield return "opengl32.dll"; yield break; }
        if (OperatingSystem.IsMacOS())
        {
            yield return "/System/Library/Frameworks/OpenGL.framework/OpenGL";
            yield break;
        }
        yield return "libGL.so.1";
        yield return "libGL.so";
        yield return "GL";
    }

    // ── Event types ──────────────────────────────────────────────────────────

    internal const int XEVENT_SIZE = 192; // sizeof(XEvent) on LP64 (24 × 8 bytes)
    internal const int X_KeyPress = 2;
    internal const int X_KeyRelease = 3;
    internal const int X_ButtonPress = 4;
    internal const int X_ButtonRelease = 5;
    internal const int X_MotionNotify = 6;
    internal const int X_FocusIn = 9;
    internal const int X_FocusOut = 10;
    internal const int X_Expose = 12;
    internal const int X_UnmapNotify = 18;
    internal const int X_ConfigureNotify = 22;
    internal const int X_PropertyNotify = 28;
    internal const int X_SelectionClear = 29;
    internal const int X_SelectionRequest = 30;
    internal const int X_SelectionNotify = 31;
    internal const int X_ClientMessage = 33;

    // ── Event masks ──────────────────────────────────────────────────────────

    internal const long EVENT_MASK =
        (1L << 0)   // KeyPressMask
        | (1L << 1) // KeyReleaseMask
        | (1L << 2) // ButtonPressMask
        | (1L << 3) // ButtonReleaseMask
        | (1L << 6) // PointerMotionMask
        | (1L << 15) // ExposureMask
        | (1L << 17) // StructureNotifyMask
        | (1L << 21) // FocusChangeMask
        | (1L << 22); // PropertyChangeMask

    // X modifier state bits.
    internal const int SHIFT_MASK = 1;
    internal const int CONTROL_MASK = 4;
    internal const int MOD1_MASK = 8;   // Alt
    internal const int MOD4_MASK = 64;  // Super/Meta

    // CreateWindow value-mask bits.
    internal const int CW_BORDER_PIXEL = 0x8;
    internal const int CW_EVENT_MASK = 0x800;
    internal const int CW_COLORMAP = 0x2000;

    internal const int INPUT_OUTPUT = 1;
    internal const int COPY_FROM_PARENT = 0;
    internal const int ALLOC_NONE = 0;
    internal const int Z_PIXMAP = 2;
    internal const int PROP_MODE_REPLACE = 0;
    internal const int ANY_PROPERTY_TYPE = 0;
    internal const ulong CURRENT_TIME = 0;

    // XSizeHints flags.
    internal const int US_POSITION = 0x1;
    internal const int US_SIZE = 0x2;
    internal const int P_POSITION = 0x4;
    internal const int P_SIZE = 0x8;
    internal const int P_MIN_SIZE = 0x10;
    internal const int P_MAX_SIZE = 0x20;

    // GLX visual attributes (for glXChooseVisual).
    internal const int GLX_USE_GL = 1;
    internal const int GLX_RGBA = 4;
    internal const int GLX_DOUBLEBUFFER = 5;
    internal const int GLX_RED_SIZE = 8;
    internal const int GLX_GREEN_SIZE = 9;
    internal const int GLX_BLUE_SIZE = 10;
    internal const int GLX_STENCIL_SIZE = 13;

    internal const uint GL_VENDOR = 0x1F00u;
    internal const uint GL_RENDERER = 0x1F01u;
    internal const uint GL_VERSION = 0x1F02u;

    // ── Keysyms (subset used for mapping) ────────────────────────────────────

    internal const ulong XK_BACKSPACE = 0xFF08;
    internal const ulong XK_TAB = 0xFF09;
    internal const ulong XK_RETURN = 0xFF0D;
    internal const ulong XK_KP_ENTER = 0xFF8D;
    internal const ulong XK_ESCAPE = 0xFF1B;
    internal const ulong XK_HOME = 0xFF50;
    internal const ulong XK_LEFT = 0xFF51;
    internal const ulong XK_UP = 0xFF52;
    internal const ulong XK_RIGHT = 0xFF53;
    internal const ulong XK_DOWN = 0xFF54;
    internal const ulong XK_PAGE_UP = 0xFF55;
    internal const ulong XK_PAGE_DOWN = 0xFF56;
    internal const ulong XK_END = 0xFF57;
    internal const ulong XK_INSERT = 0xFF63;
    internal const ulong XK_DELETE = 0xFFFF;
    internal const ulong XK_SHIFT_L = 0xFFE1;
    internal const ulong XK_SHIFT_R = 0xFFE2;
    internal const ulong XK_CONTROL_L = 0xFFE3;
    internal const ulong XK_CONTROL_R = 0xFFE4;
    internal const ulong XK_CAPS_LOCK = 0xFFE5;
    internal const ulong XK_META_L = 0xFFEB;
    internal const ulong XK_META_R = 0xFFEC;
    internal const ulong XK_ALT_L = 0xFFE9;
    internal const ulong XK_ALT_R = 0xFFEA;
    internal const ulong XK_F1 = 0xFFBE;
    internal const ulong XK_F2 = 0xFFBF;
    internal const ulong XK_F3 = 0xFFC0;
    internal const ulong XK_F4 = 0xFFC1;
    internal const ulong XK_F5 = 0xFFC2;
    internal const ulong XK_F6 = 0xFFC3;
    internal const ulong XK_F7 = 0xFFC4;
    internal const ulong XK_F8 = 0xFFC5;
    internal const ulong XK_F9 = 0xFFC6;
    internal const ulong XK_F10 = 0xFFC7;
    internal const ulong XK_F11 = 0xFFC8;
    internal const ulong XK_F12 = 0xFFC9;

    // ── Xlib imports (libX11) ────────────────────────────────────────────────

    [DllImport(X11LibraryName)] internal static extern IntPtr XOpenDisplay([MarshalAs(UnmanagedType.LPUTF8Str)] string? name);
    [DllImport(X11LibraryName)] internal static extern int XCloseDisplay(IntPtr display);
    [DllImport(X11LibraryName)] internal static extern int XDefaultScreen(IntPtr display);
    [DllImport(X11LibraryName)] internal static extern int XDisplayWidth(IntPtr display, int screen);
    [DllImport(X11LibraryName)] internal static extern int XDisplayHeight(IntPtr display, int screen);
    [DllImport(X11LibraryName)] internal static extern ulong XRootWindow(IntPtr display, int screen);
    [DllImport(X11LibraryName)] internal static extern IntPtr XDefaultVisual(IntPtr display, int screen);
    [DllImport(X11LibraryName)] internal static extern int XDefaultDepth(IntPtr display, int screen);
    [DllImport(X11LibraryName)] internal static extern ulong XDefaultColormap(IntPtr display, int screen);
    [DllImport(X11LibraryName)] internal static extern ulong XCreateSimpleWindow(IntPtr display, ulong parent, int x, int y, int w, int h, int border, ulong background, ulong borderColor);
    [DllImport(X11LibraryName)] internal static extern ulong XCreateWindow(IntPtr display, ulong parent, int x, int y, int w, int h, int borderWidth, int depth, int @class, IntPtr visual, long valueMask, ref XSetWindowAttributes attributes);
    [DllImport(X11LibraryName)] internal static extern ulong XCreateColormap(IntPtr display, ulong w, IntPtr visual, int alloc);
    [DllImport(X11LibraryName)] internal static extern void XMapWindow(IntPtr display, ulong w);
    [DllImport(X11LibraryName)] internal static extern void XUnmapWindow(IntPtr display, ulong w);
    [DllImport(X11LibraryName)] internal static extern void XDestroyWindow(IntPtr display, ulong w);
    [DllImport(X11LibraryName)] internal static extern void XSelectInput(IntPtr display, ulong w, long eventMask);
    [DllImport(X11LibraryName)] internal static extern void XFlush(IntPtr display);
    [DllImport(X11LibraryName)] internal static extern void XSync(IntPtr display, [MarshalAs(UnmanagedType.I1)] bool discard);
    [DllImport(X11LibraryName)] internal static extern void XNextEvent(IntPtr display, byte[] eventBuffer);
    [DllImport(X11LibraryName)] internal static extern int XPending(IntPtr display);
    [DllImport(X11LibraryName)] internal static extern void XStoreName(IntPtr display, ulong w, [MarshalAs(UnmanagedType.LPUTF8Str)] string name);
    [DllImport(X11LibraryName)] internal static extern ulong XInternAtom(IntPtr display, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, [MarshalAs(UnmanagedType.I1)] bool onlyIfExists);
    [DllImport(X11LibraryName)] internal static extern int XChangeProperty(IntPtr display, ulong w, ulong property, ulong type, int format, int mode, byte[] data, int nelements);
    [DllImport(X11LibraryName)] internal static extern int XGetWindowProperty(IntPtr display, ulong w, ulong property, long offset, long length, [MarshalAs(UnmanagedType.I1)] bool delete, ulong reqType, out ulong actualType, out int actualFormat, out int nItems, out int bytesAfter, out IntPtr propData);
    [DllImport(X11LibraryName)] internal static extern int XFree(IntPtr data);
    [DllImport(X11LibraryName)] internal static extern int XSetWMProtocols(IntPtr display, ulong w, ulong[] protocols, int count);
    [DllImport(X11LibraryName)] internal static extern int XSendEvent(IntPtr display, ulong w, [MarshalAs(UnmanagedType.I1)] bool propagate, long eventMask, byte[] eventBuffer);
    [DllImport(X11LibraryName)] internal static extern void XMoveWindow(IntPtr display, ulong w, int x, int y);
    [DllImport(X11LibraryName)] internal static extern void XResizeWindow(IntPtr display, ulong w, int width, int height);
    [DllImport(X11LibraryName)] internal static extern void XMoveResizeWindow(IntPtr display, ulong w, int x, int y, int width, int height);
    [DllImport(X11LibraryName)] internal static extern IntPtr XCreateGC(IntPtr display, ulong drawable, long valueMask, IntPtr values);
    [DllImport(X11LibraryName)] internal static extern void XFreeGC(IntPtr display, IntPtr gc);
    [DllImport(X11LibraryName)] internal static extern int XPutImage(IntPtr display, ulong drawable, IntPtr gc, IntPtr image, int srcX, int srcY, int destX, int destY, int width, int height);
    [DllImport(X11LibraryName)] internal static extern IntPtr XCreateImage(IntPtr display, IntPtr visual, int depth, int format, int offset, IntPtr data, int width, int height, int bitmapPad, int bytesPerLine);
    [DllImport(X11LibraryName)] internal static extern int XDestroyImage(IntPtr image);
    [DllImport(X11LibraryName)] internal static extern int XLookupString(byte[] eventStruct, byte[] buffer, int bufferSize, out ulong keysym, IntPtr composeStatus);
    [DllImport(X11LibraryName)] internal static extern int XSetSelectionOwner(IntPtr display, ulong selection, ulong owner, ulong time);
    [DllImport(X11LibraryName)] internal static extern ulong XGetSelectionOwner(IntPtr display, ulong selection);
    [DllImport(X11LibraryName)] internal static extern int XConvertSelection(IntPtr display, ulong selection, ulong target, ulong property, ulong requestor, ulong time);
    [DllImport(X11LibraryName)] internal static extern IntPtr XAllocSizeHints();
    [DllImport(X11LibraryName)] internal static extern void XSetWMNormalHints(IntPtr display, ulong w, IntPtr hints);
    [DllImport(X11LibraryName)] internal static extern int XkbSetDetectableAutoRepeat(IntPtr display, [MarshalAs(UnmanagedType.I1)] bool detectable, [MarshalAs(UnmanagedType.I1)] out bool supported);
    [DllImport(X11LibraryName)] internal static extern int XMatchVisualInfo(IntPtr display, int screen, int depth, int @class, out XVisualInfo info);

    /// <summary>XVisualInfo (Xlib LP64 layout, 64 bytes) — used for GLX context creation on the default visual.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct XVisualInfo
    {
        public IntPtr visual;
        public ulong visualid;
        public int screen;
        public uint depth;
        public int @class;
        public ulong redMask;
        public ulong greenMask;
        public ulong blueMask;
        public int colormapSize;
        public uint bitsPerRgb;
        public ulong pad0;
        public ulong pad1;
    }

    // XSetErrorHandler keeps bad-window races from killing the process.
    private delegate int XErrorHandler(IntPtr display, IntPtr errorEvent);
    private static readonly XErrorHandler _ignoreErrors = (_, _) => 0;
    private static bool _errorHandlerSet;

    [DllImport(X11LibraryName)] private static extern IntPtr XSetErrorHandler(XErrorHandler handler);

    internal static void InstallErrorSuppression()
    {
        if (_errorHandlerSet) return;
        _errorHandlerSet = true;
        XSetErrorHandler(_ignoreErrors);
    }

    // Explicit offsets matching the Xlib LP64 layout — Sequential packing is not guaranteed to
    // insert the natural padding after the int fields, which silently corrupts event_mask.
    [StructLayout(LayoutKind.Explicit, Size = 104)]
    internal struct XSetWindowAttributes
    {
        [FieldOffset(0)] public ulong backgroundPixmap;
        [FieldOffset(8)] public ulong backgroundPixel;
        [FieldOffset(16)] public ulong borderPixmap;
        [FieldOffset(24)] public ulong borderPixel;
        [FieldOffset(32)] public int bitGravity;
        [FieldOffset(36)] public int winGravity;
        [FieldOffset(40)] public int backingStore;
        [FieldOffset(48)] public ulong backingPlanes;
        [FieldOffset(56)] public ulong backingPixel;
        [FieldOffset(64)] public int overrideRedirect;
        [FieldOffset(68)] public int saveUnder;
        [FieldOffset(72)] public long eventMask;
        [FieldOffset(80)] public long doNotPropagate;
        [FieldOffset(88)] public ulong colormap;
        [FieldOffset(96)] public IntPtr cursor;
    }

    /// <summary>
    /// Sets window minimum/max size via WM_NORMAL_HINTS. Pass the same values twice for a
    /// fixed-size window. Returns false when hints could not be applied.
    /// </summary>
    internal static void SetSizeHints(IntPtr display, ulong window, int minWidth, int minHeight, int? maxWidth, int? maxHeight)
    {
        var hints = XAllocSizeHints();
        if (hints == IntPtr.Zero) return;
        // XSizeHints fields (LP64): flags@0, min_width@40, min_height@48, max_width@56, max_height@64.
        try
        {
            var flags = P_MIN_SIZE;
            Marshal.WriteInt64(hints, 0, flags);
            Marshal.WriteInt32(hints, 40, Math.Max(1, minWidth));
            Marshal.WriteInt32(hints, 48, Math.Max(1, minHeight));
            if (maxWidth is { } maxW && maxHeight is { } maxH)
            {
                Marshal.WriteInt64(hints, 0, flags | P_MAX_SIZE);
                Marshal.WriteInt32(hints, 56, Math.Max(1, maxW));
                Marshal.WriteInt32(hints, 64, Math.Max(1, maxH));
            }
            XSetWMNormalHints(display, window, hints);
        }
        finally
        {
            XFree(hints);
        }
    }

    /// <summary>Sets the UTF-8 window title: _NET_WM_NAME for modern WMs plus XStoreName fallback.</summary>
    internal static void SetWindowTitle(IntPtr display, ulong window, ulong utf8StringAtom, string title)
    {
        XStoreName(display, window, title);
        if (utf8StringAtom != 0)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes(title);
            XChangeProperty(display, window, utf8StringAtom, utf8StringAtom, 8, PROP_MODE_REPLACE, bytes, bytes.Length);
        }
    }

    // ── GLX imports (libGL) ──────────────────────────────────────────────────

    [DllImport(GlLibraryName)] internal static extern IntPtr glXCreateContext(IntPtr display, ref XVisualInfo visualInfo, IntPtr shareList, [MarshalAs(UnmanagedType.I1)] bool direct);
    [DllImport(GlLibraryName)] internal static extern int glXMakeCurrent(IntPtr display, ulong drawable, IntPtr context);
    [DllImport(GlLibraryName)] internal static extern void glXSwapBuffers(IntPtr display, ulong drawable);
    [DllImport(GlLibraryName)] internal static extern void glXDestroyContext(IntPtr display, IntPtr context);

    internal const int VISUAL_CLASS_TRUE_COLOR = 4;
}
