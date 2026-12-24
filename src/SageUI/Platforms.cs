using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SageUI;

/// <summary>
/// Chooses the default platform backend for the current environment:
/// <list type="bullet">
///   <item>SAGEUI_HEADLESS=1 (or "true") forces the headless backend.</item>
///   <item>On Linux without DISPLAY/WAYLAND_DISPLAY the headless backend is used.</item>
///   <item>On Linux with a display, SageUI's own native X11 backend is used (no SDL needed).</item>
///   <item>Otherwise SDL3 is used (Windows/macOS); a missing native library falls back to headless.</item>
/// </list>
/// </summary>
public static class Platforms
{
    /// <summary>Detects the best platform backend for this environment.</summary>
    public static IPlatformBackend DetectDefault()
    {
        var env = Environment.GetEnvironmentVariable("SAGEUI_HEADLESS");
        if (env is "1" or "true" or "True") return new SageUI.Headless.HeadlessPlatform();

        if (OperatingSystem.IsLinux()
            && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"))
            && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        {
            return new SageUI.Headless.HeadlessPlatform();
        }

        if (OperatingSystem.IsLinux())
        {
            // SageUI's own windowing: native X11 (works under XWayland too). Falls back to
            // SDL3, then headless, when libX11 or the display is unavailable.
            try
            {
                if (AppDefaults.X11Factory is { } x11) return x11();
                return new SageUI.X11.X11Platform();
            }
            catch (DllNotFoundException ex) { Console.Error.WriteLine($"[SageUI] X11 backend unavailable: {ex.Message}"); }
            catch (InvalidOperationException ex) { Console.Error.WriteLine($"[SageUI] X11 backend unavailable: {ex.Message}"); }
        }

        try
        {
            return new SageUI.Sdl.SdlPlatform();
        }
        catch (DllNotFoundException)
        {
            return new SageUI.Headless.HeadlessPlatform();
        }
    }

    /// <summary>Detects the best GPU-accelerated platform backend (native X11/GLX on Linux, SDL3 elsewhere).</summary>
    public static IPlatformBackend DetectGpuDefault()
    {
        var env = Environment.GetEnvironmentVariable("SAGEUI_HEADLESS");
        if (env is "1" or "true" or "True") return new SageUI.Headless.HeadlessPlatform();

        if (OperatingSystem.IsLinux()
            && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
        {
            try
            {
                if (AppDefaults.X11GpuFactory is { } x11Gpu) return x11Gpu();
                return new SageUI.X11.X11Platform(enableGpu: true);
            }
            catch (DllNotFoundException ex) { Console.Error.WriteLine($"[SageUI] X11 (GPU) backend unavailable: {ex.Message}"); }
            catch (InvalidOperationException ex) { Console.Error.WriteLine($"[SageUI] X11 (GPU) backend unavailable: {ex.Message}"); }
        }

        try
        {
            return new SageUI.Sdl.SdlPlatform(enableGpu: true);
        }
        catch (DllNotFoundException)
        {
            return new SageUI.Headless.HeadlessPlatform();
        }
    }
}

internal static class Bootstrap
{
    // Runs once when the SageUI umbrella assembly is loaded; wires the default factories
    // that AppBuilder uses when no explicit platform/renderer was configured.
    [ModuleInitializer]
    internal static void Init() => SageUIBootstrapping.EnsureDefaults();
}

/// <summary>
/// Registers the default platform/renderer factories. Idempotent; also invoked explicitly by
/// <c>AppBuilder</c> (via reflection) because module initializers do not reliably run when the
/// assembly is loaded through <c>Assembly.Load</c> alone.
/// </summary>
public static class SageUIBootstrapping
{
    /// <summary>Wires the default factories (safe to call multiple times).</summary>
    public static void EnsureDefaults()
    {
        AppDefaults.PlatformFactory ??= Platforms.DetectDefault;
        AppDefaults.RendererFactory ??= () => new SageUI.Skia.SkiaRenderer();
        AppDefaults.SdlFactory ??= () => new SageUI.Sdl.SdlPlatform();
        AppDefaults.SdlGpuFactory ??= () => new SageUI.Sdl.SdlPlatform(enableGpu: true);
        AppDefaults.X11Factory ??= () => new SageUI.X11.X11Platform();
        AppDefaults.X11GpuFactory ??= () => new SageUI.X11.X11Platform(enableGpu: true);
        AppDefaults.PlatformGpuFactory ??= Platforms.DetectGpuDefault;
        AppDefaults.GpuRendererFactory ??= () => new SageUI.Skia.SkiaGpuRenderer();
        AppDefaults.HeadlessFactory ??= () => new SageUI.Headless.HeadlessPlatform();
        AppDefaults.SoftwarePlatformFactory ??= () => new SageUI.Software.SoftwarePlatform();
        AppDefaults.SoftwareRendererFactory ??= () => new SageUI.Software.SoftwareRenderer();
    }
}

/// <summary>Global factories mirroring <see cref="Ui"/>: the entry helpers most apps need.</summary>
public static class SageUIApp
{
    /// <summary>Creates an application with environment-detected platform and Skia renderer.</summary>
    public static AppBuilder Create(string name = "SageUI App") => App.Create(name);
}
