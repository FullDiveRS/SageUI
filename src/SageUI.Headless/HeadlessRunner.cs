using SageUI;

namespace SageUI.Headless;

/// <summary>
/// Runs an <see cref="AppBuilder"/> in one of two modes: normally (platform loop) or, when
/// <c>--screenshot &lt;path&gt;</c> is passed on the command line, headless with a fixed number
/// of frames and a PNG snapshot written to <paramref name="path"/>. Samples share this helper.
/// </summary>
public static class HeadlessRunner
{
    /// <summary>Screenshot command-line flag.</summary>
    public const string Flag = "--screenshot";

    static HeadlessRunner()
    {
        // Defensive self-registration: samples/tests may never touch the umbrella assembly.
        AppDefaults.HeadlessFactory ??= () => new HeadlessPlatform();
        AppDefaults.RendererFactory ??= () => new SageUI.Skia.SkiaRenderer();
        AppDefaults.PlatformFactory ??= DetectPlatform;
    }

    static IPlatformBackend DetectPlatform()
    {
        var env = Environment.GetEnvironmentVariable("SAGEUI_HEADLESS");
        if (env is "1" or "true" or "True") return new HeadlessPlatform();
        if (OperatingSystem.IsLinux()
            && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"))
            && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
            return new HeadlessPlatform();
        if (OperatingSystem.IsLinux())
        {
            // SageUI's own windowing: native X11 first (no SDL needed), via the registered
            // factory or reflection (avoids a hard reference).
            try
            {
                if (AppDefaults.X11Factory is { } x11) return x11();
                var x11Type = Type.GetType("SageUI.X11.X11Platform, SageUI.X11", throwOnError: false);
                if (x11Type != null) return (IPlatformBackend)Activator.CreateInstance(x11Type)!;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[SageUI] X11 backend unavailable: {ex.Message}");
            }
        }
        // Try SDL through the registered factory or reflection (avoids a hard reference).
        try
        {
            if (AppDefaults.SdlFactory is { } f) return f();
            var type = Type.GetType("SageUI.Sdl.SdlPlatform, SageUI.Sdl", throwOnError: false);
            if (type != null) return (IPlatformBackend)Activator.CreateInstance(type)!;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[SageUI] SDL backend unavailable: {ex.Message}");
        }
        return new HeadlessPlatform();
    }

    /// <summary>Runs the app (interactive) or captures a headless screenshot (CLI flag).</summary>
    public static int RunOrScreenshot(AppBuilder app, string[] args, int frames = 30, Action<App>? onBuilt = null)
    {
        var screenshotIdx = Array.IndexOf(args, Flag);
        if (screenshotIdx >= 0 && screenshotIdx + 1 < args.Length)
        {
            var path = args[screenshotIdx + 1];
            app.Headless();
            var built = app.Build();
            onBuilt?.Invoke(built);
            for (var i = 0; i < frames; i++) built.Frame();
            built.Windows[0].RenderFrame(); // final deterministic render
            if (Environment.GetEnvironmentVariable("SAGEUI_DEBUG_LAYOUT") == "1")
            {
                built.Windows[0].Content?.DebugDump(Console.Out);
                Console.WriteLine($"window client: {built.Windows[0].ClientSize}");
            }
            var window = (HeadlessWindow)built.Windows[0].Backend;
            var dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (dir?.Length > 0) Directory.CreateDirectory(dir);
            File.WriteAllBytes(path, window.CapturePng());
            Console.WriteLine($"Screenshot saved: {Path.GetFullPath(path)}");
            built.Dispose();
            return 0;
        }
        app.Run();
        return 0;
    }
}
