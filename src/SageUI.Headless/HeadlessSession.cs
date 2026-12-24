using SageUI;
using SageUI.Skia;
using SkiaSharp;

namespace SageUI.Headless;

/// <summary>
/// Convenience harness for deterministic UI tests and screenshot capture. Wraps an app running
/// on the headless platform and exposes frame stepping, input simulation and PNG snapshots.
/// </summary>
public sealed class HeadlessSession : IDisposable
{
    internal HeadlessSession(App app)
    {
        App = app;
        Platform = (HeadlessPlatform)app.Platform;
        Window = app.Windows.Count > 0 ? (HeadlessWindow)app.Windows[0].Backend : null;
    }

    /// <summary>The headless application.</summary>
    public App App { get; }

    /// <summary>The headless platform (virtual clock, input pump).</summary>
    public HeadlessPlatform Platform { get; }

    /// <summary>The first window, or null when the app opens windows lazily.</summary>
    public HeadlessWindow? Window { get; private set; }

    /// <summary>Re-reads the first app window (call after opening windows at runtime).</summary>
    public HeadlessSession TrackFirstWindow()
    {
        if (App.Windows.Count > 0)
            Window ??= (HeadlessWindow)App.Windows[0].Backend;
        return this;
    }

    // ── Frames & time ────────────────────────────────────────────────────────

    /// <summary>Runs <paramref name="frames"/> iterations of the app loop (dispatch, timers, rendering).</summary>
    public HeadlessSession RunFrames(int frames = 1)
    {
        for (var i = 0; i < frames; i++) App.Frame();
        return this;
    }

    /// <summary>Advances virtual time and runs <paramref name="frames"/> frames.</summary>
    public HeadlessSession AdvanceTime(long milliseconds, int frames = 1)
    {
        Platform.AdvanceTime(milliseconds);
        return RunFrames(frames);
    }

    // ── Input simulation shortcuts ───────────────────────────────────────────

    /// <summary>Clicks at a window position on the tracked window.</summary>
    public HeadlessSession Click(double x, double y)
    {
        Window?.Click(x, y);
        return RunFrames();
    }

    /// <summary>Clicks at a position on a specific window.</summary>
    public HeadlessSession Click(HeadlessWindow window, double x, double y)
    {
        window.Click(x, y);
        return RunFrames();
    }

    /// <summary>Types text into the tracked window's focused control.</summary>
    public HeadlessSession Type(string text)
    {
        Window?.Type(text);
        return RunFrames();
    }

    /// <summary>Presses (and releases) a key on the tracked window.</summary>
    public HeadlessSession KeyPress(Key key, KeyModifiers modifiers = KeyModifiers.None, string? text = null)
    {
        Window?.KeyPress(key, modifiers, text);
        return RunFrames();
    }

    // ── Snapshots ────────────────────────────────────────────────────────────

    /// <summary>Snapshot bytes (PNG) of the current frame of the tracked window.</summary>
    public byte[] SnapshotPng()
    {
        if (Window == null) return [];
        // Render once so the snapshot reflects the latest state.
        var window = App.Windows.Count > 0 ? App.Windows[0] : null;
        window?.RenderFrame();
        return Window.TargetPng();
    }

    /// <summary>Saves a PNG snapshot of the tracked window.</summary>
    public string SaveSnapshot(string path) => SaveSnapshot(Window!, path);

    /// <summary>Saves a PNG snapshot of the given window to a file and returns the path.</summary>
    public string SaveSnapshot(HeadlessWindow window, string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (dir?.Length > 0) Directory.CreateDirectory(dir);
        var windowApp = App.Windows.Count > 0 ? App.Windows[0] : null;
        windowApp?.RenderFrame();
        File.WriteAllBytes(path, window.TargetPng());
        return path;
    }

    /// <summary>Searches the content tree of the tracked window for a named widget.</summary>
    public Widget? Find(string name) => Window == null ? null : App.Windows.FirstOrDefault()?.Content?.Find(name);

    /// <summary>The content widget of the tracked window's app window.</summary>
    public Widget? Content => App.Windows.Count > 0 ? App.Windows[0].Content : null;

    /// <inheritdoc />
    public void Dispose() => App.Dispose();
}

/// <summary>Factory methods for headless sessions.</summary>
public static class HeadlessTestSession
{
    /// <summary>
    /// Creates a headless app with one window configured by <paramref name="configure"/>,
    /// runs one frame so layout completes, and returns the session.
    /// </summary>
    public static HeadlessSession Create(Action<WindowBuilder>? configure = null, double width = 800, double height = 600, Theme? theme = null)
    {
        var app = App.Create("HeadlessTest")
            .Platform(new HeadlessPlatform())
            .Renderer(new SkiaRenderer())
            .Theme(theme ?? Theme.Dark())
            .QuitOnLastWindowClosed(false)
            .Window(w =>
            {
                w.Title("Test Window").Size(width, height);
                configure?.Invoke(w);
            });
        var session = new HeadlessSession(app.Build());
        session.RunFrames();
        return session;
    }

    /// <summary>Creates a session from a widget tree directly.</summary>
    public static HeadlessSession CreateFromContent(Widget content, double width = 800, double height = 600, Theme? theme = null)
    {
        var app = App.Create("HeadlessTest")
            .Platform(new HeadlessPlatform())
            .Renderer(new SkiaRenderer())
            .Theme(theme ?? Theme.Dark())
            .QuitOnLastWindowClosed(false)
            .Window(w => w.Title("Test Window").Size(width, height).Content(content));
        var session = new HeadlessSession(app.Build());
        session.RunFrames();
        return session;
    }
}
