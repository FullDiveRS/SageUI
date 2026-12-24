namespace SageUI;

/// <summary>Default platform/renderer factories, populated by the SageUI umbrella package (or set manually).</summary>
public static class AppDefaults
{
    /// <summary>Creates the default platform backend (native X11 on Linux, SDL3 elsewhere, headless without a display).</summary>
    public static Func<IPlatformBackend>? PlatformFactory { get; set; }

    /// <summary>Creates the default GPU-accelerated platform backend; registered by the SageUI umbrella package.</summary>
    public static Func<IPlatformBackend>? PlatformGpuFactory { get; set; }

    /// <summary>Creates the default renderer (Skia).</summary>
    public static Func<IRenderer>? RendererFactory { get; set; }

    /// <summary>Creates the SDL3 desktop backend; registered by the SageUI umbrella package.</summary>
    public static Func<IPlatformBackend>? SdlFactory { get; set; }

    /// <summary>Creates the SDL3 desktop backend with GPU-accelerated rendering; registered by the SageUI.Sdl package.</summary>
    public static Func<IPlatformBackend>? SdlGpuFactory { get; set; }

    /// <summary>Creates SageUI's own native X11 backend (Linux, no SDL); registered by the SageUI.X11 package.</summary>
    public static Func<IPlatformBackend>? X11Factory { get; set; }

    /// <summary>Creates the native X11 backend with GPU-accelerated rendering (GLX); registered by the SageUI.X11 package.</summary>
    public static Func<IPlatformBackend>? X11GpuFactory { get; set; }

    /// <summary>Creates the headless backend; registered by the SageUI umbrella package.</summary>
    public static Func<IPlatformBackend>? HeadlessFactory { get; set; }

    /// <summary>Creates the software platform (windowless CPU rendering); registered by the SageUI.Software package.</summary>
    public static Func<IPlatformBackend>? SoftwarePlatformFactory { get; set; }

    /// <summary>Creates the GPU renderer (Skia/OpenGL); registered by the SageUI.Skia package.</summary>
    public static Func<IRenderer>? GpuRendererFactory { get; set; }

    /// <summary>Creates the software renderer (pure-CPU Skia raster); registered by the SageUI.Software package.</summary>
    public static Func<IRenderer>? SoftwareRendererFactory { get; set; }
}

/// <summary>A repeating timer owned by the application. Cancel via <see cref="Cancel"/>.</summary>
public sealed class UiTimer
{
    internal long NextDue;
    internal bool Cancelled;

    internal UiTimer(TimeSpan interval, Action tick)
    {
        Interval = interval;
        Tick = tick;
    }

    /// <summary>Interval between ticks.</summary>
    public TimeSpan Interval { get; set; }

    /// <summary>The callback invoked on each tick.</summary>
    public Action Tick { get; set; }

    /// <summary>Whether the timer is still scheduled.</summary>
    public bool IsRunning => !Cancelled;

    /// <summary>Stops the timer.</summary>
    public void Cancel() => Cancelled = true;
}

/// <summary>
/// A running SageUI application: owns windows, the theme, timers and the dispatch queue.
/// Create with <see cref="Create"/>, configure windows with <see cref="Window"/>, then call <see cref="Run"/>.
/// </summary>
public sealed class App : IDisposable
{
    readonly List<Window> _windows = [];
    readonly List<(long DueMs, Action Action)> _dispatch = [];
    readonly List<UiTimer> _timers = [];
    bool _quitPending;

    internal App(string name, Theme theme, IPlatformBackend platform, IRenderer renderer)
    {
        Name = name;
        Theme = theme;
        Platform = platform;
        Renderer = renderer;
        TextMetrics = renderer.TextMetrics;
        QuitOnLastWindowClosed = true;
    }

    /// <summary>Entry point: <c>App.Create("My App").Window(...).Run()</c> — or <c>.Start()</c> to build and run in one call.</summary>
    public static AppBuilder Create(string name = "SageUI App") => new(name);

    /// <summary>Application name.</summary>
    public string Name { get; }

    /// <summary>Active theme.</summary>
    public Theme Theme { get; set; }

    /// <summary>The platform backend (windows + event loop).</summary>
    public IPlatformBackend Platform { get; }

    /// <summary>The rendering backend.</summary>
    public IRenderer Renderer { get; }

    /// <summary>Text measurement service (from the renderer).</summary>
    public ITextMetrics? TextMetrics { get; }

    /// <summary>Clipboard.</summary>
    public IClipboard Clipboard => Platform.Clipboard;

    /// <summary>Monotonic application clock in milliseconds.</summary>
    public long NowMilliseconds => Platform.NowMilliseconds;

    /// <summary>Open windows.</summary>
    public IReadOnlyList<Window> Windows => _windows;

    /// <summary>Whether closing the last window ends the event loop (default true).</summary>
    public bool QuitOnLastWindowClosed { get; set; }

    // ── Windows ──────────────────────────────────────────────────────────────

    /// <summary>Creates a window. Configure via the <see cref="WindowBuilder"/> (title, size, content…).</summary>
    public Window Window(Action<WindowBuilder>? configure = null)
    {
        var builder = new WindowBuilder();
        configure?.Invoke(builder);
        return builder.Build(this);
    }

    /// <summary>Creates a window with a title and content in one call.</summary>
    public Window Window(string title, Widget content, double width = 900, double height = 600)
    {
        return Window(w => w.Title(title).Size(width, height).Content(content));
    }

    internal void RemoveWindow(Window window)
    {
        _windows.Remove(window);
        if (QuitOnLastWindowClosed && _windows.Count == 0) Quit();
    }

    internal void WindowCreatedInternal(Window window) => _windows.Add(window);

    // ── Event loop ───────────────────────────────────────────────────────────

    /// <summary>Builds any pending windows and runs the event loop until quit.</summary>
    public void Run()
    {
        UiServices.Publish(this);
        try
        {
            Platform.RunLoop(Frame);
        }
        finally
        {
            UiServices.Unpublish();
        }
    }

    /// <summary>
    /// Runs one iteration of the application frame: processes due dispatch items and timers,
    /// renders dirty windows. Public so test harnesses and screenshot tools can step manually.
    /// </summary>
    public void Frame()
    {
        var now = Platform.NowMilliseconds;

        // Due dispatch items.
        for (var i = _dispatch.Count - 1; i >= 0; i--)
        {
            if (_dispatch[i].DueMs <= now)
            {
                var action = _dispatch[i].Action;
                _dispatch.RemoveAt(i);
                action();
            }
        }

        // Due timers.
        foreach (var timer in _timers)
        {
            if (timer.Cancelled) continue;
            if (timer.NextDue <= now)
            {
                timer.NextDue = now + (long)timer.Interval.TotalMilliseconds;
                timer.Tick();
            }
        }
        _timers.RemoveAll(t => t.Cancelled);

        // Render dirty windows.
        foreach (var window in _windows.ToList())
        {
            if (window.NeedsRender) window.RenderFrame();
        }

        if (_windows.Count == 0 && QuitOnLastWindowClosed && !_quitPending) Platform.Quit();
    }

    /// <summary>Stops the event loop after the current frame.</summary>
    public void Quit()
    {
        _quitPending = true;
        Platform.Quit();
    }

    // ── Dispatch & timers ────────────────────────────────────────────────────

    /// <summary>Runs an action on the next frame (call from background threads at your own risk; SageUI is single-threaded).</summary>
    public void Invoke(Action action) => _dispatch.Add((Platform.NowMilliseconds, action));

    /// <summary>Runs an action after a delay, on the UI loop.</summary>
    public void InvokeLater(Action action, TimeSpan delay) =>
        _dispatch.Add((Platform.NowMilliseconds + (long)delay.TotalMilliseconds, action));

    /// <summary>Schedules a repeating timer; returns a handle to cancel it.</summary>
    public UiTimer Every(TimeSpan interval, Action tick)
    {
        var timer = new UiTimer(interval, tick)
        {
            NextDue = Platform.NowMilliseconds + (long)interval.TotalMilliseconds,
        };
        _timers.Add(timer);
        return timer;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var w in _windows.ToList()) w.Close();
        _timers.Clear();
        _dispatch.Clear();
        Platform.Dispose();
        Renderer.Dispose();
    }
}
