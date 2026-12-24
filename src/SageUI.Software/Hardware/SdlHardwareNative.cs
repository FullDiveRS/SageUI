using System.Runtime.InteropServices;

namespace SageUI.Software.Hardware;

/// <summary>
/// Low-level bindings to SDL3 (audio streams, input, display, GL context) loaded dynamically — the
/// SageUI.Software assembly stays usable without SDL3; every call site checks
/// <see cref="SdlHardwareNative.Loaded"/> first and degrades gracefully.
/// A second dynamic binding (libGL) provides <c>glGetString</c> for GPU identification.
/// SDL 3.2+ API — verified against SDL 3.4.20.
/// </summary>
internal static class SdlHardwareNative
{
    internal const string SdlLibraryName = "SDL3";
    internal const string X11LibraryName = "X11";
    internal const string GlLibraryName = "GL";
    static bool _resolverSet;
    static IntPtr _sdlHandle;
    static IntPtr _x11Handle;
    static IntPtr _glHandle;

    /// <summary>True when the SDL3 native library is loadable on this machine.</summary>
    internal static bool Loaded => TryLoadSdl();

    static bool TryLoadSdl()
    {
        RegisterResolver();
        if (_sdlHandle != IntPtr.Zero) return true;
        foreach (var candidate in SdlCandidates())
        {
            if (NativeLibrary.TryLoad(candidate, out _sdlHandle)) return true;
        }
        return false;
    }

    static IEnumerable<string> SdlCandidates()
    {
        if (OperatingSystem.IsWindows()) { yield return "SDL3.dll"; }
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

    static void RegisterResolver()
    {
        if (_resolverSet) return;
        _resolverSet = true;
        NativeLibrary.SetDllImportResolver(typeof(SdlHardwareNative).Assembly, (name, _, _) =>
        {
            if (name == SdlLibraryName)
            {
                if (_sdlHandle != IntPtr.Zero) return _sdlHandle;
                foreach (var candidate in SdlCandidates())
                {
                    if (NativeLibrary.TryLoad(candidate, out _sdlHandle)) return _sdlHandle;
                }
            }
            else if (name == X11LibraryName)
            {
                if (_x11Handle != IntPtr.Zero) return _x11Handle;
                foreach (var candidate in new[] { "libX11.so.6", "libX11.dylib", "X11" })
                {
                    if (NativeLibrary.TryLoad(candidate, out _x11Handle)) return _x11Handle;
                }
            }
            else if (name == GlLibraryName)
            {
                if (_glHandle != IntPtr.Zero) return _glHandle;
                foreach (var candidate in new[] { "libGL.so.1", "libGL.dylib", "libGL.so" })
                {
                    if (NativeLibrary.TryLoad(candidate, out _glHandle)) return _glHandle;
                }
            }
            return IntPtr.Zero;
        });
    }

    // ── Constants (SDL3, verified against SDL 3.4.20 headers) ────────────────

    internal const uint SDL_INIT_VIDEO = 0x00000020u;
    internal const uint SDL_INIT_AUDIO = 0x00000010u;
    internal const uint SDL_INIT_GAMEPAD = 0x00002000u;

    internal const ushort SDL_AUDIO_S16LE = 0x8010;

    internal const uint SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK = 0xFFFFFFFFu;
    internal const uint SDL_AUDIO_DEVICE_DEFAULT_RECORDING = 0xFFFFFFFEu;

    internal const ulong SDL_WINDOW_OPENGL = 0x0000000000000002ul;
    internal const ulong SDL_WINDOW_HIDDEN = 0x0000000000000008ul;

    internal const int SDL_GL_RED_SIZE = 0, SDL_GL_GREEN_SIZE = 1, SDL_GL_BLUE_SIZE = 2, SDL_GL_ALPHA_SIZE = 3;
    internal const int SDL_GL_DOUBLEBUFFER = 5, SDL_GL_STENCIL_SIZE = 7;
    internal const int SDL_GL_CONTEXT_PROFILE_MASK = 21, SDL_GL_CONTEXT_PROFILE_CORE = 1;
    internal const int SDL_GL_CONTEXT_MAJOR_VERSION = 17, SDL_GL_CONTEXT_MINOR_VERSION = 18;

    internal const uint GL_VENDOR = 0x1F00u;
    internal const uint GL_RENDERER = 0x1F01u;
    internal const uint GL_VERSION = 0x1F02u;

    internal const int SDL_HINT_OVERRIDE = 2;
    internal const string SDL_HINT_AUDIO_DRIVER = "SDL_AUDIO_DRIVER";  // renamed from SDL_AUDIODRIVER in SDL3

    [DllImport(SdlLibraryName, EntryPoint = "SDL_SetHintWithPriority")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_SetHintWithPriority([MarshalAs(UnmanagedType.LPUTF8Str)] string name, [MarshalAs(UnmanagedType.LPUTF8Str)] string value, int priority);

    // ── Init / errors ────────────────────────────────────────────────────────

    [DllImport(SdlLibraryName, EntryPoint = "SDL_InitSubSystem")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_InitSubSystem(uint flags);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_QuitSubSystem")] internal static extern void SDL_QuitSubSystem(uint flags);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_WasInit")] internal static extern uint SDL_WasInit(uint flags);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetError")] internal static extern IntPtr SDL_GetError();

    [DllImport(SdlLibraryName, EntryPoint = "SDL_free")] internal static extern void SDL_free(IntPtr ptr);

    internal static string LastError()
    {
        var ptr = SDL_GetError();
        return ptr == IntPtr.Zero ? "" : Marshal.PtrToStringUTF8(ptr) ?? "";
    }

    // ── Audio (SDL3 audio streams replace the SDL2 device-queue API) ─────────

    [StructLayout(LayoutKind.Sequential)]
    internal struct SDL_AudioSpec
    {
        public ushort format;   // SDL_AudioFormat
        public int channels;
        public int freq;
    }

    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetAudioPlaybackDevices")] internal static extern IntPtr SDL_GetAudioPlaybackDevices(out int count);
    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetAudioRecordingDevices")] internal static extern IntPtr SDL_GetAudioRecordingDevices(out int count);
    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetAudioDeviceName")] internal static extern IntPtr SDL_GetAudioDeviceName(uint deviceId);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetAudioDeviceFormat")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_GetAudioDeviceFormat(uint deviceId, out SDL_AudioSpec spec, out int sampleFrames);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_OpenAudioDeviceStream")]
    internal static extern IntPtr SDL_OpenAudioDeviceStream(uint deviceId, in SDL_AudioSpec spec, IntPtr callback, IntPtr userdata);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_DestroyAudioStream")] internal static extern void SDL_DestroyAudioStream(IntPtr stream);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_PutAudioStreamData")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_PutAudioStreamData(IntPtr stream, byte[] data, int length);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetAudioStreamData")] internal static extern int SDL_GetAudioStreamData(IntPtr stream, byte[] data, int length);
    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetAudioStreamAvailable")] internal static extern int SDL_GetAudioStreamAvailable(IntPtr stream);
    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetAudioStreamQueued")] internal static extern int SDL_GetAudioStreamQueued(IntPtr stream);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_ClearAudioStream")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_ClearAudioStream(IntPtr stream);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_PauseAudioStreamDevice")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_PauseAudioStreamDevice(IntPtr stream);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_ResumeAudioStreamDevice")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_ResumeAudioStreamDevice(IntPtr stream);

    /// <summary>Reads the id array returned by SDL_GetAudioPlaybackDevices / SDL_GetAudioRecordingDevices.</summary>
    internal static List<uint> ReadDeviceIds(IntPtr arrayPtr, int count)
    {
        var result = new List<uint>(Math.Max(0, count));
        if (arrayPtr != IntPtr.Zero && count > 0)
        {
            var ids = new int[count];
            Marshal.Copy(arrayPtr, ids, 0, count);
            foreach (var id in ids) result.Add((uint)id);
        }
        SDL_free(arrayPtr);
        return result;
    }

    // ── Display ──────────────────────────────────────────────────────────────

    [StructLayout(LayoutKind.Sequential)]
    internal struct SDL_Rect { public int X, Y, W, H; }

    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetDisplays")] internal static extern IntPtr SDL_GetDisplays(out int count);
    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetDisplayName")] internal static extern IntPtr SDL_GetDisplayName(uint displayId);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetDisplayBounds")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_GetDisplayBounds(uint displayId, out SDL_Rect rect);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetDisplayContentScale")] internal static extern float SDL_GetDisplayContentScale(uint displayId);

    internal static List<uint> ReadDisplayIds(IntPtr arrayPtr, int count) => ReadDeviceIds(arrayPtr, count);

    // ── Input ────────────────────────────────────────────────────────────────

    [DllImport(SdlLibraryName, EntryPoint = "SDL_PumpEvents")] internal static extern void SDL_PumpEvents();
    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetKeyboardState")] internal static extern IntPtr SDL_GetKeyboardState(out int numKeys);
    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetMouseState")] internal static extern uint SDL_GetMouseState(out float x, out float y);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetJoysticks")] internal static extern IntPtr SDL_GetJoysticks(out int count);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_IsGamepad")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_IsGamepad(uint instanceId);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetGamepadNameForID")] internal static extern IntPtr SDL_GetGamepadNameForID(uint instanceId);
    [DllImport(SdlLibraryName, EntryPoint = "SDL_OpenGamepad")] internal static extern IntPtr SDL_OpenGamepad(uint instanceId);
    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetGamepadName")] internal static extern IntPtr SDL_GetGamepadName(IntPtr gamepad);
    [DllImport(SdlLibraryName, EntryPoint = "SDL_CloseGamepad")] internal static extern void SDL_CloseGamepad(IntPtr gamepad);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetGamepadButton")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_GetGamepadButton(IntPtr gamepad, int button);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_GetGamepadAxis")] internal static extern short SDL_GetGamepadAxis(IntPtr gamepad, int axis);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_RumbleGamepad")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_RumbleGamepad(IntPtr gamepad, ushort lowFrequency, ushort highFrequency, uint durationMs);

    // ── OpenGL window helpers (for GPU identification) ───────────────────────

    [DllImport(SdlLibraryName, EntryPoint = "SDL_CreateWindow")]
    internal static extern IntPtr SDL_CreateWindow([MarshalAs(UnmanagedType.LPUTF8Str)] string title, int w, int h, ulong flags);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_DestroyWindow")] internal static extern void SDL_DestroyWindow(IntPtr window);
    [DllImport(SdlLibraryName, EntryPoint = "SDL_GL_CreateContext")] internal static extern IntPtr SDL_GL_CreateContext(IntPtr window);
    [DllImport(SdlLibraryName, EntryPoint = "SDL_GL_DestroyContext")] internal static extern void SDL_GL_DestroyContext(IntPtr context);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_GL_MakeCurrent")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_GL_MakeCurrent(IntPtr window, IntPtr context);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_GL_SetAttribute")]
    [return: MarshalAs(UnmanagedType.I1)]
    internal static extern bool SDL_GL_SetAttribute(int attr, int value);

    [DllImport(SdlLibraryName, EntryPoint = "SDL_GL_GetProcAddress")]
    internal static extern IntPtr SDL_GL_GetProcAddress([MarshalAs(UnmanagedType.LPUTF8Str)] string proc);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr GlGetStringDelegate(uint name);

    /// <summary>Applies GL attributes suitable for a context used for GPU identification.</summary>
    internal static void SetGlAttributes()
    {
        SDL_GL_SetAttribute(SDL_GL_RED_SIZE, 8);
        SDL_GL_SetAttribute(SDL_GL_GREEN_SIZE, 8);
        SDL_GL_SetAttribute(SDL_GL_BLUE_SIZE, 8);
        SDL_GL_SetAttribute(SDL_GL_ALPHA_SIZE, 8);
        SDL_GL_SetAttribute(SDL_GL_DOUBLEBUFFER, 1);
        SDL_GL_SetAttribute(SDL_GL_STENCIL_SIZE, 8);
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_PROFILE_MASK, SDL_GL_CONTEXT_PROFILE_CORE);
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_MAJOR_VERSION, 3);
        SDL_GL_SetAttribute(SDL_GL_CONTEXT_MINOR_VERSION, 3);
    }

    /// <summary>Creates a hidden 1×1 GL context and reads the GPU identity strings; null when unavailable.
    /// Prefers SDL3 when present, and falls back to a direct X11/GLX probe on Linux otherwise.</summary>
    internal static (string Vendor, string Renderer, string Version)? QueryGlStrings()
    {
        if (!TryLoadSdl())
        {
            // No SDL3 — SageUI's own X11 backend can still identify the GPU via GLX.
            return GlX11FallbackProbe.Query();
        }
        if (!SDL_InitSubSystem(SDL_INIT_VIDEO) && SDL_WasInit(SDL_INIT_VIDEO) == 0)
            return GlX11FallbackProbe.Query();

        SetGlAttributes();
        var probe = SDL_CreateWindow("sageui-gpu-probe", 1, 1, SDL_WINDOW_OPENGL | SDL_WINDOW_HIDDEN);
        if (probe == IntPtr.Zero) return null;
        try
        {
            var context = SDL_GL_CreateContext(probe);
            if (context == IntPtr.Zero) return null;
            try
            {
                if (!SDL_GL_MakeCurrent(probe, context)) return null;
                // glGetString must come from the library that owns the current context —
                // SDL_GL_GetProcAddress guarantees that; dlopen'ing libGL separately does not.
                var proc = SDL_GL_GetProcAddress("glGetString");
                if (proc == IntPtr.Zero) return null;
                var glGetString = Marshal.GetDelegateForFunctionPointer<GlGetStringDelegate>(proc);
                var vendor = GlString(glGetString, GL_VENDOR);
                var renderer = GlString(glGetString, GL_RENDERER);
                var version = GlString(glGetString, GL_VERSION);
                if (renderer == null) return null;
                return (vendor ?? "", renderer, version ?? "");
            }
            finally
            {
                SDL_GL_DestroyContext(context);
            }
        }
        finally
        {
            SDL_DestroyWindow(probe);
        }
    }

    static string? GlString(GlGetStringDelegate glGetString, uint name)
    {
        var ptr = glGetString(name);
        return ptr == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(ptr);
    }
}

/// <summary>
/// GPU identification without SDL3: opens the X display directly and creates a GLX context via
/// Xlib + libGL. Used by <see cref="SdlHardwareNative.QueryGlStrings"/> when SDL3 is missing so
/// hardware reporting keeps working with SageUI's own X11 backend.
/// </summary>
internal static class GlX11FallbackProbe
{
    internal const string X11LibraryName = "X11";
    internal const string GlLibraryName = "GL";
    internal const int GLX_RGBA = 4, GLX_RED_SIZE = 8, GLX_GREEN_SIZE = 9, GLX_BLUE_SIZE = 10;

    [DllImport(X11LibraryName)] internal static extern IntPtr XOpenDisplay([MarshalAs(UnmanagedType.LPUTF8Str)] string? name);
    [DllImport(X11LibraryName)] internal static extern int XCloseDisplay(IntPtr display);
    [DllImport(X11LibraryName)] internal static extern int XDefaultScreen(IntPtr display);
    [DllImport(X11LibraryName)] internal static extern ulong XRootWindow(IntPtr display, int screen);
    [DllImport(X11LibraryName)] internal static extern ulong XCreateSimpleWindow(IntPtr display, ulong parent, int x, int y, int w, int h, int border, ulong background, ulong borderColor);
    [DllImport(X11LibraryName)] internal static extern void XDestroyWindow(IntPtr display, ulong w);
    [DllImport(X11LibraryName)] internal static extern void XFlush(IntPtr display);

    [DllImport(GlLibraryName)] internal static extern IntPtr glXChooseVisual(IntPtr display, int screen, int[] attribList);
    [DllImport(GlLibraryName)] internal static extern IntPtr glXCreateContext(IntPtr display, IntPtr visualInfo, IntPtr shareList, [MarshalAs(UnmanagedType.I1)] bool direct);
    [DllImport(GlLibraryName)] internal static extern int glXMakeCurrent(IntPtr display, ulong drawable, IntPtr context);
    [DllImport(GlLibraryName)] internal static extern void glXDestroyContext(IntPtr display, IntPtr context);
    [DllImport(GlLibraryName)] internal static extern IntPtr glXGetProcAddress([MarshalAs(UnmanagedType.LPUTF8Str)] string proc);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate IntPtr GlGetStringDelegate(uint name);

    /// <summary>Reads GPU identity through a GLX context; null when unavailable.</summary>
    internal static (string Vendor, string Renderer, string Version)? Query()
    {
        var display = XOpenDisplay(null);
        if (display == IntPtr.Zero) return null;
        try
        {
            var screen = XDefaultScreen(display);
            var visual = glXChooseVisual(display, screen, [GLX_RGBA, GLX_RED_SIZE, 1, GLX_GREEN_SIZE, 1, GLX_BLUE_SIZE, 1, 0]);
            if (visual == IntPtr.Zero) return null;
            var window = XCreateSimpleWindow(display, XRootWindow(display, screen), 0, 0, 1, 1, 0, 0, 0);
            try
            {
                var context = glXCreateContext(display, visual, IntPtr.Zero, true);
                if (context == IntPtr.Zero) return null;
                try
                {
                    if (glXMakeCurrent(display, window, context) == 0) return null;
                    var proc = glXGetProcAddress("glGetString");
                    if (proc == IntPtr.Zero) return null;
                    var glGetString = Marshal.GetDelegateForFunctionPointer<GlGetStringDelegate>(proc);
                    var vendor = GlString(glGetString, 0x1F00u);
                    var renderer = GlString(glGetString, 0x1F01u);
                    var version = GlString(glGetString, 0x1F02u);
                    if (renderer == null) return null;
                    return (vendor ?? "", renderer, version ?? "");
                }
                finally
                {
                    glXDestroyContext(display, context);
                }
            }
            finally
            {
                XDestroyWindow(display, window);
                XFlush(display);
            }
        }
        finally
        {
            XCloseDisplay(display);
        }
    }

    static string? GlString(GlGetStringDelegate glGetString, uint name)
    {
        var ptr = glGetString(name);
        return ptr == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(ptr);
    }
}

/// <summary>Thrown when a hardware API is used without SDL3 or the required subsystem being available.</summary>
public class HardwareUnavailableException : InvalidOperationException
{
    /// <summary>Creates the exception with a diagnostic message.</summary>
    public HardwareUnavailableException(string message) : base(message) { }
}
