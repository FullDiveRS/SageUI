using System.Runtime.InteropServices;

namespace SageUI.Sdl;

/// <summary>
/// Hand-written SDL3 interop: a small P/Invoke surface (no NuGet binding package needed) plus a
/// DllImport resolver that loads the versioned native library on each platform
/// (libSDL3.so.0 / SDL3.dll / libSDL3.dylib). SDL 3.2+ API — verified against SDL 3.4.20.
/// </summary>
internal static class SdlNative
{
    internal const string LibraryName = "SDL3";
    static IntPtr _handle;
    static bool _resolverSet;

    /// <summary>Loads the native library eagerly and returns true on success.</summary>
    public static bool TryLoadLibrary()
    {
        RegisterResolver();
        if (_handle != IntPtr.Zero) return true;
        foreach (var candidate in Candidates())
        {
            if (NativeLibrary.TryLoad(candidate, out _handle)) return true;
        }
        return false;
    }

    static void RegisterResolver()
    {
        if (_resolverSet) return;
        _resolverSet = true;
        NativeLibrary.SetDllImportResolver(typeof(SdlNative).Assembly, (name, _, _) =>
        {
            if (name == LibraryName)
            {
                if (_handle != IntPtr.Zero) return _handle;
                foreach (var candidate in Candidates())
                {
                    if (NativeLibrary.TryLoad(candidate, out _handle)) return _handle;
                }
            }
            return IntPtr.Zero;
        });
    }

    static IEnumerable<string> Candidates()
    {
        if (OperatingSystem.IsWindows())
        {
            yield return "SDL3.dll";
        }
        else if (OperatingSystem.IsMacOS())
        {
            yield return "libSDL3.dylib";
            yield return "libSDL3.0.dylib";
            yield return "libSDL3-3.0.0.dylib";
        }
        else
        {
            yield return "libSDL3.so.0";
            yield return "libSDL3.so";
            yield return "SDL3";
        }
    }

    // ── Constants (SDL3, verified against SDL 3.4.20 headers) ────────────────

    internal const uint SDL_INIT_VIDEO = 0x00000020u;

    // Window flags are Uint64 in SDL3. Windows are shown by default unless SDL_WINDOW_HIDDEN.
    internal const ulong SDL_WINDOW_OPENGL = 0x0000000000000002ul;
    internal const ulong SDL_WINDOW_HIDDEN = 0x0000000000000008ul;
    internal const ulong SDL_WINDOW_RESIZABLE = 0x0000000000000020ul;

    // SDL_GLAttr values (unchanged from SDL2 numbering).
    internal const int SDL_GL_RED_SIZE = 0;
    internal const int SDL_GL_GREEN_SIZE = 1;
    internal const int SDL_GL_BLUE_SIZE = 2;
    internal const int SDL_GL_ALPHA_SIZE = 3;
    internal const int SDL_GL_DOUBLEBUFFER = 5;
    internal const int SDL_GL_DEPTH_SIZE = 6;
    internal const int SDL_GL_STENCIL_SIZE = 7;
    internal const int SDL_GL_CONTEXT_MAJOR_VERSION = 17;
    internal const int SDL_GL_CONTEXT_MINOR_VERSION = 18;
    internal const int SDL_GL_CONTEXT_PROFILE_MASK = 21;
    internal const int SDL_GL_CONTEXT_PROFILE_CORE = 1;
    internal const int SDL_WINDOWPOS_CENTERED = unchecked((int)0x2FFF0000u);
    internal const int SDL_WINDOWPOS_UNDEFINED = unchecked((int)0x1FFF0000u);

    internal const uint SDL_PIXELFORMAT_ARGB8888 = 0x16362004u;
    internal const uint SDL_PIXELFORMAT_BGRA8888 = 0x16862004u;

    // In SDL3 the SDL_WINDOWEVENT umbrella is gone: window events arrive as direct
    // event types (0x200/0x201 are reserved for sdl2-compat).
    internal const uint SDL_QUIT = 0x100;
    internal const uint SDL_EVENT_WINDOW_EXPOSED = 0x204;
    internal const uint SDL_EVENT_WINDOW_MOVED = 0x205;
    internal const uint SDL_EVENT_WINDOW_RESIZED = 0x206;
    internal const uint SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED = 0x207;
    internal const uint SDL_EVENT_WINDOW_MINIMIZED = 0x209;
    internal const uint SDL_EVENT_WINDOW_MAXIMIZED = 0x20A;
    internal const uint SDL_EVENT_WINDOW_RESTORED = 0x20B;
    internal const uint SDL_EVENT_WINDOW_FOCUS_GAINED = 0x20E;
    internal const uint SDL_EVENT_WINDOW_FOCUS_LOST = 0x20F;
    internal const uint SDL_EVENT_WINDOW_CLOSE_REQUESTED = 0x210;
    internal const uint SDL_KEYDOWN = 0x300;
    internal const uint SDL_KEYUP = 0x301;
    internal const uint SDL_TEXTINPUT = 0x303;
    internal const uint SDL_MOUSEMOTION = 0x400;
    internal const uint SDL_MOUSEBUTTONDOWN = 0x401;
    internal const uint SDL_MOUSEBUTTONUP = 0x402;
    internal const uint SDL_MOUSEWHEEL = 0x403;

    internal const ushort KMOD_SHIFT = 0x0003;
    internal const ushort KMOD_CTRL = 0x00C0;
    internal const ushort KMOD_ALT = 0x0300;
    internal const ushort KMOD_GUI = 0x0C00;

    // SDL_Event is a 128-byte union in SDL 3.4; we parse fields by offset.
    internal const int EventSize = 128;

    // ── Imports ──────────────────────────────────────────────────────────────

    [DllImport(LibraryName, EntryPoint = "SDL_Init")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_Init(uint flags);

    [DllImport(LibraryName, EntryPoint = "SDL_Quit")] internal static extern void SDL_Quit();
    [DllImport(LibraryName, EntryPoint = "SDL_GetError")] internal static extern IntPtr SDL_GetError();

    [DllImport(LibraryName, EntryPoint = "SDL_CreateWindow")]
    internal static extern IntPtr SDL_CreateWindow([MarshalAs(UnmanagedType.LPUTF8Str)] string title, int w, int h, ulong flags);

    [DllImport(LibraryName, EntryPoint = "SDL_SetWindowPosition")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_SetWindowPosition(IntPtr window, int x, int y);
    [DllImport(LibraryName, EntryPoint = "SDL_DestroyWindow")] internal static extern void SDL_DestroyWindow(IntPtr window);
    [DllImport(LibraryName, EntryPoint = "SDL_GetWindowSize")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_GetWindowSize(IntPtr window, out int w, out int h);

    [DllImport(LibraryName, EntryPoint = "SDL_SetWindowSize")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_SetWindowSize(IntPtr window, int w, int h);

    [DllImport(LibraryName, EntryPoint = "SDL_SetWindowTitle")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_SetWindowTitle(IntPtr window, [MarshalAs(UnmanagedType.LPUTF8Str)] string title);

    [DllImport(LibraryName, EntryPoint = "SDL_SetWindowMinimumSize")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_SetWindowMinimumSize(IntPtr window, int w, int h);

    [DllImport(LibraryName, EntryPoint = "SDL_GetWindowID")] internal static extern uint SDL_GetWindowID(IntPtr window);

    [DllImport(LibraryName, EntryPoint = "SDL_ShowWindow")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_ShowWindow(IntPtr window);

    [DllImport(LibraryName, EntryPoint = "SDL_HideWindow")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_HideWindow(IntPtr window);

    // ── OpenGL support ───────────────────────────────────────────────────────

    [DllImport(LibraryName, EntryPoint = "SDL_GL_SetAttribute")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_GL_SetAttribute(int attr, int value);

    [DllImport(LibraryName, EntryPoint = "SDL_GL_GetAttribute")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_GL_GetAttribute(int attr, out int value);

    [DllImport(LibraryName, EntryPoint = "SDL_GL_CreateContext")] internal static extern IntPtr SDL_GL_CreateContext(IntPtr window);

    [DllImport(LibraryName, EntryPoint = "SDL_GL_DestroyContext")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_GL_DestroyContext(IntPtr context);

    [DllImport(LibraryName, EntryPoint = "SDL_GL_MakeCurrent")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_GL_MakeCurrent(IntPtr window, IntPtr context);

    [DllImport(LibraryName, EntryPoint = "SDL_GL_SwapWindow")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_GL_SwapWindow(IntPtr window);

    [DllImport(LibraryName, EntryPoint = "SDL_GL_SetSwapInterval")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_GL_SetSwapInterval(int interval);

    /// <summary>Applies the standard GL attributes for Skia GPU rendering (RGBA8, double-buffered, stencil 8, Core 3.3).</summary>
    internal static void SetGlAttributes()
    {
        SDL_GL_SetAttribute(SDL_GL_RED_SIZE, 8);
        SDL_GL_SetAttribute(SDL_GL_GREEN_SIZE, 8);
        SDL_GL_SetAttribute(SDL_GL_BLUE_SIZE, 8);
        SDL_GL_SetAttribute(SDL_GL_ALPHA_SIZE, 8);
        SDL_GL_SetAttribute(SDL_GL_DOUBLEBUFFER, 1);
        SDL_GL_SetAttribute(SDL_GL_DEPTH_SIZE, 0);
        SDL_GL_SetAttribute(SDL_GL_STENCIL_SIZE, 8);
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_PROFILE_MASK, SDL_GL_CONTEXT_PROFILE_CORE);
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_MAJOR_VERSION, 3);
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_MINOR_VERSION, 3);
    }

    [DllImport(LibraryName, EntryPoint = "SDL_GetWindowSurface")] internal static extern IntPtr SDL_GetWindowSurface(IntPtr window);
    [DllImport(LibraryName, EntryPoint = "SDL_UpdateWindowSurface")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_UpdateWindowSurface(IntPtr window);

    [DllImport(LibraryName, EntryPoint = "SDL_BlitSurface")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_BlitSurface(IntPtr src, IntPtr srcRect, IntPtr dst, IntPtr dstRect);

    // SDL3 signature: SDL_CreateSurfaceFrom(int width, int height, SDL_PixelFormat format, void *pixels, int pitch).
    [DllImport(LibraryName, EntryPoint = "SDL_CreateSurfaceFrom")]
    internal static extern IntPtr SDL_CreateSurfaceFrom(int width, int height, uint format, IntPtr pixels, int pitch);

    [DllImport(LibraryName, EntryPoint = "SDL_DestroySurface")] internal static extern void SDL_DestroySurface(IntPtr surface);

    [DllImport(LibraryName, EntryPoint = "SDL_PollEvent")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_PollEvent(byte[] events);
    [DllImport(LibraryName, EntryPoint = "SDL_GetTicks")] internal static extern ulong SDL_GetTicks();
    [DllImport(LibraryName, EntryPoint = "SDL_Delay")] internal static extern void SDL_Delay(uint ms);

    [DllImport(LibraryName, EntryPoint = "SDL_StartTextInput")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_StartTextInput(IntPtr window);

    [DllImport(LibraryName, EntryPoint = "SDL_StopTextInput")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_StopTextInput(IntPtr window);

    [DllImport(LibraryName, EntryPoint = "SDL_GetClipboardText")] internal static extern IntPtr SDL_GetClipboardText();

    [DllImport(LibraryName, EntryPoint = "SDL_SetClipboardText")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_SetClipboardText([MarshalAs(UnmanagedType.LPUTF8Str)] string text);

    [DllImport(LibraryName, EntryPoint = "SDL_HasClipboardText")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_HasClipboardText();

    [DllImport(LibraryName, EntryPoint = "SDL_free")] internal static extern void SDL_free(IntPtr ptr);

    internal static string LastError()
    {
        var ptr = SDL_GetError();
        return ptr == IntPtr.Zero ? "" : Marshal.PtrToStringUTF8(ptr) ?? "";
    }
}
