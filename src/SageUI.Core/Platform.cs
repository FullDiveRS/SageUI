namespace SageUI;

/// <summary>Describes a window to create.</summary>
public sealed class WindowSpec
{
    /// <summary>Window title.</summary>
    public string Title { get; set; } = "SageUI";

    /// <summary>Initial client width in pixels.</summary>
    public double Width { get; set; } = 900;

    /// <summary>Initial client height in pixels.</summary>
    public double Height { get; set; } = 600;

    /// <summary>Minimum width; 0 means unrestricted.</summary>
    public double MinWidth { get; set; }

    /// <summary>Minimum height; 0 means unrestricted.</summary>
    public double MinHeight { get; set; }

    /// <summary>Whether the user can resize the window.</summary>
    public bool Resizable { get; set; } = true;

    /// <summary>Whether to center the window on the screen.</summary>
    public bool Centered { get; set; } = true;

    /// <summary>Creates the window hidden; call <c>window.Show()</c> later.</summary>
    public bool Hidden { get; set; }
}

/// <summary>Clipboard access.</summary>
public interface IClipboard
{
    /// <summary>Current clipboard text, or null when empty or non-text.</summary>
    string? GetText();

    /// <summary>Sets the clipboard text.</summary>
    void SetText(string text);

    /// <summary>True when the clipboard currently holds text.</summary>
    bool HasText { get; }
}

/// <summary>An empty clipboard used when the platform has none.</summary>
public sealed class NullClipboard : IClipboard
{
    /// <inheritdoc />
    public string? GetText() => null;

    /// <inheritdoc />
    public void SetText(string text) { }

    /// <inheritdoc />
    public bool HasText => false;
}

/// <summary>
/// Platform integration: creates windows, pumps the event loop and owns the clipboard.
/// Implementations: <see cref="SageUI.Sdl.SdlPlatform"/> (real desktop windows) and
/// <see cref="SageUI.Headless.HeadlessPlatform"/> (off-screen, deterministic).
/// </summary>
public interface IPlatformBackend : IDisposable
{
    /// <summary>Human-readable backend name for diagnostics.</summary>
    string Name { get; }

    /// <summary>Creates a window with the given spec.</summary>
    IWindowBackend CreateWindow(WindowSpec spec);

    /// <summary>
    /// Runs the platform event loop until <see cref="Quit"/> is called or the last window closes.
    /// <paramref name="onFrame"/> is invoked once per loop iteration; the application renders
    /// dirty windows and runs timers/dispatch inside it.
    /// </summary>
    void RunLoop(Action onFrame);

    /// <summary>Requests loop exit.</summary>
    void Quit();

    /// <summary>Monotonic clock in milliseconds, used for timers and animations.</summary>
    long NowMilliseconds { get; }

    /// <summary>Clipboard for this platform.</summary>
    IClipboard Clipboard { get; }
}

/// <summary>A native window managed by a platform backend.</summary>
public interface IWindowBackend : IDisposable
{
    /// <summary>Current client size in pixels.</summary>
    Size ClientSize { get; }

    /// <summary>Window title.</summary>
    string Title { get; set; }

    /// <summary>Whether the window is visible.</summary>
    bool IsVisible { get; set; }

    /// <summary>The render target this window draws into.</summary>
    IRenderTarget RenderTarget { get; }

    /// <summary>Raised after the client size changed.</summary>
    event Action<Size>? Resized;

    /// <summary>Raised when the user asked to close the window (title bar X).</summary>
    event Action? CloseRequested;

    /// <summary>Raised when a key is pressed.</summary>
    event Action<KeyEvent>? KeyDown;

    /// <summary>Raised when a key is released.</summary>
    event Action<KeyEvent>? KeyUp;

    /// <summary>Raised when the platform's input method produced text.</summary>
    event Action<TextInputEventArgs>? TextInput;

    /// <summary>Raised when a mouse button is pressed.</summary>
    event Action<MouseEvent>? MouseDown;

    /// <summary>Raised when a mouse button is released.</summary>
    event Action<MouseEvent>? MouseUp;

    /// <summary>Raised when the mouse moves.</summary>
    event Action<MouseEvent>? MouseMove;

    /// <summary>Raised on mouse wheel / trackpad scroll.</summary>
    event Action<WheelEventArgs>? Wheel;

    /// <summary>Requests that this window be redrawn on the next frame.</summary>
    void Invalidate();

    /// <summary>Closes the window immediately.</summary>
    void Close();
}

/// <summary>Process-wide services shared by widgets (set by <see cref="App"/> on startup).</summary>
public static class UiServices
{
    /// <summary>Text measurement, provided by the active renderer.</summary>
    public static ITextMetrics? TextMetrics { get; internal set; }

    /// <summary>The active renderer, used for image decoding.</summary>
    public static IRenderer? Renderer { get; internal set; }

    /// <summary>The running application, or null before startup.</summary>
    public static App? App { get; internal set; }

    internal static void Publish(App app)
    {
        App = app;
        Renderer = app.Renderer;
        TextMetrics = app.TextMetrics;
    }

    internal static void Unpublish()
    {
        App = null;
        Renderer = null;
        TextMetrics = null;
    }
}
