using System.Reflection;

namespace SageUI;

/// <summary>Configures a window before it is created. Used with <c>App.Create().Window(w => w...)</c>.</summary>
public sealed class WindowBuilder
{
    WindowSpec _spec = new();
    Widget? _content;
    Action<Window>? _onReady;
    Action<Window>? _onClose;
    Theme? _theme;

    /// <summary>Sets the window title.</summary>
    public WindowBuilder Title(string title) { _spec.Title = title; return this; }

    /// <summary>Sets the initial client size in pixels.</summary>
    public WindowBuilder Size(double width, double height) { _spec.Width = width; _spec.Height = height; return this; }

    /// <summary>Sets the minimum window size.</summary>
    public WindowBuilder MinSize(double width, double height) { _spec.MinWidth = width; _spec.MinHeight = height; return this; }

    /// <summary>Whether the window is user-resizable (default true).</summary>
    public WindowBuilder Resizable(bool resizable) { _spec.Resizable = resizable; return this; }

    /// <summary>Whether the window opens centered (default true).</summary>
    public WindowBuilder Centered(bool centered) { _spec.Centered = centered; return this; }

    /// <summary>Sets the root content widget.</summary>
    public WindowBuilder Content(Widget content) { _content = content; return this; }

    /// <summary>Overrides the app theme for this window.</summary>
    public WindowBuilder Theme(Theme theme) { _theme = theme; return this; }

    /// <summary>Callback when the window was created and is ready.</summary>
    public WindowBuilder OnReady(Action<Window> onReady) { _onReady = onReady; return this; }

    /// <summary>Callback when the window closes.</summary>
    public WindowBuilder OnClose(Action<Window> onClose) { _onClose = onClose; return this; }

    internal Window Build(App app)
    {
        var backend = app.Platform.CreateWindow(_spec);
        var window = new Window(app, _spec, backend);
        if (_theme != null) window.ThemeOverride = _theme;
        if (_content != null) window.Content = _content;
        app.WindowCreatedInternal(window);
        _onReady?.Invoke(window);
        window.Closing += w => _onClose?.Invoke(w);
        return window;
    }
}

/// <summary>Configures the application before it starts. Used with <c>App.Create().Theme(...).Window(...).Run()</c>.</summary>
public sealed class AppBuilder
{
    enum PlatformChoice { None, Sdl, X11, Headless, Gpu, Software }

    readonly string _name;
    Theme? _theme;
    IPlatformBackend? _platform;
    IRenderer? _renderer;
    PlatformChoice _platformChoice;
    readonly List<Action<WindowBuilder>> _windows = [];
    Action<App>? _onReady;
    bool _quitOnLastWindowClosed = true;

    internal AppBuilder(string name) => _name = name;

    /// <summary>Sets the application theme.</summary>
    public AppBuilder Theme(Theme theme) { _theme = theme; return this; }

    /// <summary>Uses a specific platform backend (windowing + event loop).</summary>
    public AppBuilder Platform(IPlatformBackend platform) { _platform = platform; return this; }

    /// <summary>Uses a specific renderer.</summary>
    public AppBuilder Renderer(IRenderer renderer) { _renderer = renderer; return this; }

    /// <summary>Forces the SDL3 desktop backend (real windows). Resolved at Build time.</summary>
    public AppBuilder Sdl()
    {
        _platformChoice = PlatformChoice.Sdl;
        return this;
    }

    /// <summary>
    /// Forces SageUI's own native X11 backend (Linux only): real windows through Xlib/GLX with
    /// no SDL dependency. Throws when no X display is reachable.
    /// </summary>
    public AppBuilder X11()
    {
        _platformChoice = PlatformChoice.X11;
        return this;
    }

    /// <summary>Forces the headless backend (off-screen windows; tests and screenshots). Resolved at Build time.</summary>
    public AppBuilder Headless()
    {
        _platformChoice = PlatformChoice.Headless;
        return this;
    }

    /// <summary>
    /// Uses GPU-accelerated rendering: SageUI's own X11/GLX windows on Linux (SDL3 windows
    /// elsewhere), drawn through Skia's GL backend. Falls back to software rendering when no
    /// GL stack is available.
    /// </summary>
    public AppBuilder Gpu()
    {
        _platformChoice = PlatformChoice.Gpu;
        return this;
    }

    /// <summary>
    /// Uses the software rendering library (pure-CPU raster, windowless off-screen windows).
    /// Best for CI, image generation and GPU-less environments.
    /// </summary>
    public AppBuilder Software()
    {
        _platformChoice = PlatformChoice.Software;
        return this;
    }

    /// <summary>Registers a window to create at startup (call multiple times for several windows).</summary>
    public AppBuilder Window(Action<WindowBuilder> configure)
    {
        _windows.Add(configure);
        return this;
    }

    /// <summary>Convenience: registers one window with title + content.</summary>
    public AppBuilder Window(string title, Widget content, double width = 900, double height = 600)
    {
        _windows.Add(w => w.Title(title).Size(width, height).Content(content));
        return this;
    }

    /// <summary>Callback once the app is built and all startup windows exist.</summary>
    public AppBuilder OnReady(Action<App> onReady) { _onReady = onReady; return this; }

    /// <summary>Whether closing the last window quits the app (default true).</summary>
    public AppBuilder QuitOnLastWindowClosed(bool quit)
    {
        _quitOnLastWindowClosed = quit;
        return this;
    }

    /// <summary>Builds the application (platform/renderer defaults resolved here).</summary>
    public App Build()
    {
        EnsureDefaultFactoriesRegistered();
        var platform = _platform ?? (_platformChoice switch
        {
            PlatformChoice.Sdl => ResolvePlatform("SageUI.Sdl", "SageUI.Sdl.SdlPlatform", () => AppDefaults.SdlFactory),
            PlatformChoice.X11 => ResolveX11Platform(),
            PlatformChoice.Gpu => ResolveGpuPlatform(),
            PlatformChoice.Headless => ResolvePlatform("SageUI.Headless", "SageUI.Headless.HeadlessPlatform", () => AppDefaults.HeadlessFactory),
            PlatformChoice.Software => ResolvePlatform("SageUI.Software", "SageUI.Software.SoftwarePlatform", () => AppDefaults.SoftwarePlatformFactory),
            _ => AppDefaults.PlatformFactory?.Invoke()
                ?? throw new InvalidOperationException(
                    "No platform backend configured. Reference the 'SageUI' umbrella package (auto-detects X11/SDL/headless) " +
                    "or call .Platform(...), .X11(), .Sdl(), .Gpu(), .Headless() or .Software() explicitly."),
        });
        var renderer = _renderer ?? (_platformChoice == PlatformChoice.Gpu ? ResolveGpuRenderer() : null)
            ?? AppDefaults.RendererFactory?.Invoke()
            ?? ResolveRenderer();
        var app = new App(_name, _theme ?? new Theme(), platform, renderer)
        {
            QuitOnLastWindowClosed = _quitOnLastWindowClosed,
        };
        UiServices.Publish(app); // so widgets can measure text/decode images before Run()
        foreach (var cfg in _windows) app.Window(cfg);
        _onReady?.Invoke(app);
        return app;
    }

    // The umbrella 'SageUI' assembly registers the default factories in its module initializer,
    // which only runs when one of its types is first touched. .X11()/.Sdl()/.Gpu() resolve
    // through those factories BEFORE any widget code runs — so make sure the umbrella assembly
    // is loaded (soft reference: it may legitimately be absent when only Core is referenced).
    static void EnsureDefaultFactoriesRegistered()
    {
        if (AppDefaults.PlatformFactory != null || AppDefaults.SdlFactory != null ||
            AppDefaults.X11Factory != null || AppDefaults.PlatformGpuFactory != null) return;
        try
        {
            // The umbrella registers its factories in a module initializer, which does not
            // reliably run on Assembly.Load alone — invoke its EnsureDefaults entry point too.
            var asm = Assembly.Load("SageUI");
            asm.GetType("SageUI.SageUIBootstrapping", throwOnError: false)
                ?.GetMethod("EnsureDefaults")?.Invoke(null, null);
        }
        catch { /* umbrella not referenced; factories stay unset */ }
    }

    // Loads a backend assembly by name (triggers its self-registration) and builds its platform.
    static IPlatformBackend ResolvePlatform(string assemblyName, string typeName, Func<Func<IPlatformBackend>?> factory)
    {
        if (factory() is { } existing) return existing();
        var asm = Assembly.Load(assemblyName);
        var type = asm.GetType(typeName, throwOnError: true)!;
        return (IPlatformBackend)Activator.CreateInstance(type)!;
    }

    // SageUI's own X11 backend (Linux). The enableGpu constructor variant is used by .Gpu().
    IPlatformBackend ResolveX11Platform()
    {
        if (AppDefaults.X11Factory is { } factory) return factory();
        var asm = Assembly.Load("SageUI.X11");
        var type = asm.GetType("SageUI.X11.X11Platform", throwOnError: true)!;
        return (IPlatformBackend)Activator.CreateInstance(type)!;
    }

    // GPU: SageUI's native X11/GLX backend on Linux, SDL3 elsewhere; falls back to the software
    // path when no GL stack exists (the platforms report via their own per-window fallback).
    IPlatformBackend ResolveGpuPlatform()
    {
        if (AppDefaults.PlatformGpuFactory is { } detect) return detect();
        if (AppDefaults.SdlGpuFactory is { } gpuFactory) return gpuFactory();
        var asm = Assembly.Load("SageUI.Sdl");
        var type = asm.GetType("SageUI.Sdl.SdlPlatform", throwOnError: true)!;
        return (IPlatformBackend)Activator.CreateInstance(type, [true])!;
    }

    IRenderer ResolveGpuRenderer()
    {
        IRenderer? gpu = AppDefaults.GpuRendererFactory?.Invoke();
        if (gpu == null)
        {
            var asm = Assembly.Load("SageUI.Skia");
            var type = asm.GetType("SageUI.Skia.SkiaGpuRenderer", throwOnError: false);
            gpu = type != null ? (IRenderer?)Activator.CreateInstance(type) : null;
        }
        if (gpu != null && IsGpuAvailable(gpu)) return gpu;
        return ResolveRenderer(); // software fallback when no GL stack exists
    }

    // Core cannot reference renderer assemblies; probe IsAvailable by reflection.
    static bool IsGpuAvailable(IRenderer renderer)
    {
        var prop = renderer.GetType().GetProperty("IsAvailable");
        return prop?.GetValue(renderer) is not false;
    }

    // Skia is the default renderer; loading its assembly also registers AppDefaults.RendererFactory.
    static IRenderer ResolveRenderer() => ResolveRendererFrom("SageUI.Skia", "SageUI.Skia.SkiaRenderer");

    static IRenderer ResolveRendererFrom(string assemblyName, string typeName)
    {
        var asm = Assembly.Load(assemblyName);
        var type = asm.GetType(typeName, throwOnError: true)!;
        return (IRenderer)Activator.CreateInstance(type)!;
    }

    /// <summary>Builds and runs the application (blocks until the last window closes).</summary>
    public void Run() => Build().Run();

    /// <summary>Builds and runs the application; synonym for <see cref="Run"/>.</summary>
    public void Start() => Run();
}
