using System.Diagnostics;
using SageUI.Skia;
using SkiaSharp;

namespace SageUI.Software;

/// <summary>
/// The software renderer: rasterizes every frame on the CPU through Skia's raster backend.
/// No GPU, no display and no graphics drivers required — this is the rendering library used
/// by the headless backend, the screenshot pipeline and any embedder that needs SageUI pixels
/// without opening a window.
/// </summary>
public sealed class SoftwareRenderer : IRenderer
{
    readonly SkiaRenderer _inner = new();

    /// <inheritdoc />
    public ITextMetrics? TextMetrics => _inner.TextMetrics;

    /// <inheritdoc />
    public ICanvas BeginFrame(int width, int height, IntPtr externalBuffer = 0, int rowBytes = 0, PixelFormat format = PixelFormat.Bgra8888) =>
        _inner.BeginFrame(width, height, externalBuffer, rowBytes, format);

    /// <summary>
    /// Begins a frame that draws into an existing bitmap (owned by the caller). Call
    /// <see cref="EndFrame"/> afterwards.
    /// </summary>
    public ICanvas BeginBitmapFrame(SKBitmap bitmap) => _inner.BeginBitmapFrame(bitmap);

    /// <summary>Bitmap holding the most recent internally-allocated frame, or null for external-buffer frames.</summary>
    public SKBitmap? LastFrameBitmap => _inner.LastFrameBitmap;

    /// <inheritdoc />
    public void EndFrame() => _inner.EndFrame();

    /// <inheritdoc />
    public IImage? LoadImage(byte[] bytes) => _inner.LoadImage(bytes);

    /// <inheritdoc />
    public IImage? LoadImage(Stream stream) => _inner.LoadImage(stream);

    /// <inheritdoc />
    public void Dispose() => _inner.Dispose();
}

/// <summary>
/// An off-screen render target backed by a CPU bitmap. Renders frames through any
/// <see cref="IRenderer"/> and encodes snapshots as PNG — no window or display involved.
/// </summary>
public sealed class SoftwareRenderTarget : IRenderTarget
{
    readonly IRenderer _renderer;
    SKBitmap? _bitmap;

    /// <summary>Creates a render target of the given pixel size.</summary>
    public SoftwareRenderTarget(IRenderer renderer, int width, int height)
    {
        _renderer = renderer;
        _bitmap = new SKBitmap(Math.Max(1, width), Math.Max(1, height), SKColorType.Bgra8888, SKAlphaType.Premul);
    }

    /// <summary>Current bitmap size.</summary>
    public Size ClientSize => _bitmap is { } b ? new Size(b.Width, b.Height) : Size.Empty;

    /// <summary>Resizes the target bitmap (existing content is discarded).</summary>
    public void Resize(int width, int height)
    {
        _bitmap?.Dispose();
        _bitmap = new SKBitmap(Math.Max(1, width), Math.Max(1, height), SKColorType.Bgra8888, SKAlphaType.Premul);
    }

    /// <summary>The underlying bitmap holding the last rendered frame (read-only view).</summary>
    public SKBitmap? Bitmap => _bitmap;

    /// <inheritdoc />
    public void Render(Size size, Action<ICanvas> draw)
    {
        // Frames must land in THIS bitmap — only SoftwareRenderer has a bitmap-frame entry point.
        var bitmap = _bitmap!;
        var sw = _renderer as SoftwareRenderer
            ?? throw new InvalidOperationException(
                "SoftwareRenderTarget requires a SoftwareRenderer (it draws into an owned bitmap).");
        var canvas = sw.BeginBitmapFrame(bitmap);
        try
        {
            draw(canvas);
        }
        finally
        {
            sw.EndFrame();
        }
    }

    /// <inheritdoc />
    public IImage? Snapshot()
    {
        if (_bitmap == null) return null;
        using var image = SKImage.FromBitmap(_bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return new SkiaImage(SKBitmap.Decode(data.ToArray()));
    }

    /// <summary>Encodes the current frame as PNG; optionally renders <paramref name="drawFirst"/> into it first.</summary>
    public byte[] EncodePng(Action<ICanvas>? drawFirst = null)
    {
        if (drawFirst != null) Render(ClientSize, drawFirst);
        if (_bitmap == null) return [];
        using var image = SKImage.FromBitmap(_bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    /// <inheritdoc />
    public void Dispose() => _bitmap?.Dispose();
}

/// <summary>
/// A windowless platform: windows render into CPU bitmaps and nothing ever touches the screen.
/// Used by the software-rendering pipeline (snapshots, embedders); for UI *tests* with input
/// simulation see <c>SageUI.Headless</c>.
/// </summary>
public sealed class SoftwarePlatform : IPlatformBackend
{
    readonly List<SoftwareWindow> _windows = [];
    readonly MemoryClipboard _clipboard = new();
    readonly Stopwatch _clock = Stopwatch.StartNew();
    bool _quit;

    /// <summary>Backend name.</summary>
    public string Name => "Software";

    /// <inheritdoc />
    public IClipboard Clipboard => _clipboard;

    /// <inheritdoc />
    public long NowMilliseconds => _clock.ElapsedMilliseconds;

    /// <inheritdoc />
    public IWindowBackend CreateWindow(WindowSpec spec)
    {
        var window = new SoftwareWindow(this, spec, new SoftwareRenderer());
        _windows.Add(window);
        return window;
    }

    internal void RemoveWindow(SoftwareWindow window) => _windows.Remove(window);

    /// <summary>Open windows.</summary>
    public IReadOnlyList<SoftwareWindow> Windows => _windows;

    /// <inheritdoc />
    public void RunLoop(Action onFrame)
    {
        while (!_quit)
            onFrame();
    }

    /// <inheritdoc />
    public void Quit() => _quit = true;

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var w in _windows.ToList()) w.Dispose();
        _windows.Clear();
    }
}

/// <summary>Simple in-memory clipboard for software-rendered windows.</summary>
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

/// <summary>An off-screen software-rendered window.</summary>
public sealed class SoftwareWindow : IWindowBackend
{
    readonly SoftwarePlatform _platform;
    readonly SoftwareRenderTarget _target;
    readonly WindowSpec _spec;
    bool _visible;

    internal SoftwareWindow(SoftwarePlatform platform, WindowSpec spec, SoftwareRenderer renderer)
    {
        _platform = platform;
        _spec = spec;
        _target = new SoftwareRenderTarget(renderer, Math.Max(1, (int)spec.Width), Math.Max(1, (int)spec.Height));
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
    public void Invalidate() { /* software windows render on demand */ }

    /// <summary>Simulates a window resize (raises <see cref="Resized"/>).</summary>
    public void SendResize(Size size)
    {
        _target.Resize((int)size.Width, (int)size.Height);
        Resized?.Invoke(size);
    }

    /// <summary>Captures the current frame as PNG bytes (renders pending state first).</summary>
    public byte[] CapturePng() => _target.EncodePng();

    /// <summary>Closes the window (raises <see cref="CloseRequested"/>, then disposes).</summary>
    public void Close()
    {
        CloseRequested?.Invoke();
        Dispose();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _platform.RemoveWindow(this);
        _target.Dispose();
    }
}

/// <summary>
/// One-call widget-to-image rendering: lays out and renders any widget tree into a PNG with a
/// single static call — no window, no event loop, no display. Great for documentation, CI
/// artifacts, thumbnails and server-side image generation.
/// </summary>
public static class UiSnapshot
{
    /// <summary>Renders the widget tree at the given size and returns the PNG bytes.</summary>
    public static byte[] RenderToPng(Widget content, Size size, Theme? theme = null) =>
        Render(content, size, theme).EncodePng();

    /// <summary>Renders the widget tree at the given size and returns the image.</summary>
    public static IImage Render(Widget content, Size size, Theme? theme = null)
    {
        var app = App.Create("SageUI.Software")
            .Platform(new SoftwarePlatform())
            .Renderer(new SoftwareRenderer())
            .Theme(theme ?? Theme.Dark())
            .QuitOnLastWindowClosed(false)
            .Window(w => w.Title("Snapshot").Size(size.Width, size.Height).Content(content));
        var built = app.Build();
        try
        {
            built.Frame();
            built.Windows[0].RenderFrame();
            return ((SoftwareWindow)built.Windows[0].Backend).RenderTarget.Snapshot()
                ?? throw new InvalidOperationException("snapshot returned no image");
        }
        finally
        {
            built.Dispose();
        }
    }

    /// <summary>Renders the widget tree and writes the PNG to <paramref name="path"/>; returns the path.</summary>
    public static string SavePng(Widget content, Size size, string path, Theme? theme = null)
    {
        var bytes = RenderToPng(content, size, theme);
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (dir?.Length > 0) Directory.CreateDirectory(dir);
        File.WriteAllBytes(path, bytes);
        return path;
    }
}
