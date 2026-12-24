using SageUI;
using SageUI.Skia;
using SageUI.Software;
using SkiaSharp;

namespace SageUI.Headless;

/// <summary>
/// Deterministic off-screen platform for tests and screenshots. Windows render into memory
/// via Skia; input is simulated by calling Send* methods; time is virtual (advanced by
/// <see cref="AdvanceTime"/>), so behavior is fully reproducible.
/// </summary>
public sealed class HeadlessPlatform : IPlatformBackend
{
    readonly List<HeadlessWindow> _windows = [];
    readonly MemoryClipboard _clipboard = new();
    long _nowMs;

    /// <summary>Backend name.</summary>
    public string Name => "Headless";

    /// <inheritdoc />
    public IClipboard Clipboard => _clipboard;

    /// <inheritdoc />
    public long NowMilliseconds => _nowMs;

    /// <inheritdoc />
    public IWindowBackend CreateWindow(WindowSpec spec)
    {
        var window = new HeadlessWindow(this, spec);
        _windows.Add(window);
        return window;
    }

    internal void RemoveWindow(HeadlessWindow window) => _windows.Remove(window);

    /// <summary>List of open windows (test access).</summary>
    public IReadOnlyList<HeadlessWindow> Windows => _windows;

    bool _quit;

    /// <inheritdoc />
    public void RunLoop(Action onFrame)
    {
        // Headless apps are usually driven frame-by-frame via a HeadlessSession; this loop
        // simply runs until Quit() (e.g. when the last window closes).
        while (!_quit)
            onFrame();
    }

    /// <summary>Advances the virtual clock without running frames.</summary>
    public void AdvanceTime(long milliseconds) => _nowMs += Math.Max(0, milliseconds);

    internal void Tick(long ms) => _nowMs += ms;

    /// <inheritdoc />
    public void Quit() => _quit = true;

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var w in _windows.ToList()) w.Dispose();
        _windows.Clear();
    }
}

/// <summary>Simple in-memory clipboard.</summary>
internal sealed class MemoryClipboard : IClipboard
{
    string? _text;

    /// <inheritdoc />
    public string? GetText() => _text;

    /// <inheritdoc />
    public void SetText(string text) => _text = text;

    /// <inheritdoc />
    public bool HasText => _text != null;
}

/// <summary>An off-screen window: bitmap render target plus input simulation hooks.</summary>
public sealed class HeadlessWindow : IWindowBackend
{
    readonly HeadlessPlatform _platform;
    readonly SoftwareRenderer _renderer;
    readonly HeadlessRenderTarget _target;
    readonly WindowSpec _spec;
    bool _visible;

    internal HeadlessWindow(HeadlessPlatform platform, WindowSpec spec)
    {
        _platform = platform;
        _spec = spec;
        _renderer = new SoftwareRenderer();
        _target = new HeadlessRenderTarget(this, _renderer, (int)spec.Width, (int)spec.Height);
        Title = spec.Title;
        _visible = !spec.Hidden;
    }

    /// <summary>Window title.</summary>
    public string Title
    {
        get => _spec.Title;
        set => _spec.Title = value;
    }

    /// <inheritdoc />
    public Size ClientSize => _target.ClientSize;

    /// <inheritdoc />
    public bool IsVisible
    {
        get => _visible;
        set => _visible = value;
    }

    /// <inheritdoc />
    public IRenderTarget RenderTarget => _target;

    /// <inheritdoc />
    public event Action<Size>? Resized;
    /// <inheritdoc />
    public event Action? CloseRequested;
    /// <inheritdoc />
    public event Action<KeyEvent>? KeyDown;
    /// <inheritdoc />
    public event Action<KeyEvent>? KeyUp;
    /// <inheritdoc />
    public event Action<TextInputEventArgs>? TextInput;
    /// <inheritdoc />
    public event Action<MouseEvent>? MouseDown;
    /// <inheritdoc />
    public event Action<MouseEvent>? MouseUp;
    /// <inheritdoc />
    public event Action<MouseEvent>? MouseMove;
    /// <inheritdoc />
    public event Action<WheelEventArgs>? Wheel;

    /// <inheritdoc />
    public void Invalidate() { /* headless renders on demand */ }

    // ── Input simulation (test API) ──────────────────────────────────────────

    /// <summary>Simulates mouse movement to a point (raises MouseMove).</summary>
    public void SendMouseMove(double x, double y) => MouseMove?.Invoke(new MouseEvent(new Point(x, y), MouseButton.None));

    /// <summary>Simulates a mouse button press.</summary>
    public void SendMouseDown(MouseButton button, double x, double y) => MouseDown?.Invoke(new MouseEvent(new Point(x, y), button));

    /// <summary>Simulates a mouse button press with modifier keys held.</summary>
    public void SendMouseDown(MouseButton button, double x, double y, KeyModifiers modifiers) =>
        MouseDown?.Invoke(new MouseEvent(new Point(x, y), button, modifiers));

    /// <summary>Simulates a mouse button release.</summary>
    public void SendMouseUp(MouseButton button, double x, double y) => MouseUp?.Invoke(new MouseEvent(new Point(x, y), button));

    /// <summary>Simulates a mouse button release with modifier keys held.</summary>
    public void SendMouseUp(MouseButton button, double x, double y, KeyModifiers modifiers) =>
        MouseUp?.Invoke(new MouseEvent(new Point(x, y), button, modifiers));

    /// <summary>Simulates a full click (press + release).</summary>
    public void Click(double x, double y, MouseButton button = MouseButton.Left)
    {
        SendMouseDown(button, x, y);
        SendMouseUp(button, x, y);
    }

    /// <summary>Simulates a mouse wheel event.</summary>
    public void SendWheel(double x, double y, double deltaX, double deltaY) =>
        Wheel?.Invoke(new WheelEventArgs(new Point(x, y), deltaX, deltaY));

    /// <summary>Simulates a key press and release (plus its <paramref name="text"/> as a TextInput event when given).</summary>
    public void KeyPress(Key key, KeyModifiers modifiers = KeyModifiers.None, string? text = null)
    {
        KeyDown?.Invoke(new KeyEvent(key, modifiers, text ?? "", repeat: false));
        if (text is { Length: > 0 }) TextInput?.Invoke(new TextInputEventArgs(text));
        KeyUp?.Invoke(new KeyEvent(key, modifiers, "", repeat: false));
    }

    /// <summary>Simulates holding a key down (single KeyDown).</summary>
    public void SendKeyDown(Key key, KeyModifiers modifiers = KeyModifiers.None, string text = "") =>
        KeyDown?.Invoke(new KeyEvent(key, modifiers, text, repeat: false));

    /// <summary>Simulates releasing a key.</summary>
    public void SendKeyUp(Key key, KeyModifiers modifiers = KeyModifiers.None) =>
        KeyUp?.Invoke(new KeyEvent(key, modifiers, "", repeat: false));

    /// <summary>Simulates the platform input method delivering text (e.g. typing).</summary>
    public void SendTextInput(string text) => TextInput?.Invoke(new TextInputEventArgs(text));

    /// <summary>Types a string character by character (TextInput per character).</summary>
    public void Type(string text)
    {
        foreach (var c in text) SendTextInput(c.ToString());
    }

    /// <summary>Simulates a window resize.</summary>
    public void SendResize(Size size)
    {
        _target.Resize((int)size.Width, (int)size.Height);
        Resized?.Invoke(size);
    }

    /// <summary>Closes the window (raises CloseRequested, then disposes).</summary>
    public void Close()
    {
        CloseRequested?.Invoke();
        Dispose();
    }

    internal byte[] TargetPng() => _target.EncodePng();

    /// <summary>Captures the current frame of this window as PNG bytes (renders pending state first).</summary>
    public byte[] CapturePng() => _target.EncodePng();

    /// <inheritdoc />
    public void Dispose()
    {
        _platform.RemoveWindow(this);
        _renderer.Dispose();
    }
}

/// <summary>Bitmap render target with PNG snapshot support (backed by SageUI.Software).</summary>
internal sealed class HeadlessRenderTarget : IRenderTarget
{
    readonly SoftwareRenderTarget _inner;

    internal HeadlessRenderTarget(HeadlessWindow window, SoftwareRenderer renderer, int width, int height)
    {
        _inner = new SoftwareRenderTarget(renderer, width, height);
    }

    /// <summary>Current bitmap size.</summary>
    public Size ClientSize => _inner.ClientSize;

    internal void Resize(int width, int height) => _inner.Resize(width, height);

    /// <inheritdoc />
    public void Render(Size size, Action<ICanvas> draw) => _inner.Render(size, draw);

    /// <inheritdoc />
    public IImage? Snapshot() => _inner.Snapshot();

    /// <summary>Raw PNG bytes of the current frame (renders a fresh frame first when a draw action is given).</summary>
    public byte[] EncodePng(Action<ICanvas>? drawFirst = null) => _inner.EncodePng(drawFirst);

    /// <inheritdoc />
    public void Dispose() => _inner.Dispose();
}
