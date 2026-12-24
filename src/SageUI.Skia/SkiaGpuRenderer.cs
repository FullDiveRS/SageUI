using SkiaSharp;

namespace SageUI.Skia;

/// <summary>
/// GPU-accelerated rendering: draws widgets through Skia's OpenGL backend (GRContext) into the
/// current GL framebuffer (typically an SDL OpenGL window's default framebuffer, id 0). The
/// hosting window must have a current GL context when frames render. Falls back gracefully:
/// context creation is attempted in the constructor, and <see cref="IsAvailable"/> reports
/// success so callers can switch to <see cref="SkiaRenderer"/> (software) when no GL stack exists.
/// </summary>
public sealed class SkiaGpuRenderer : IRenderer
{
    readonly GRContext? _context;
    GRBackendRenderTarget? _renderTarget;
    SKSurface? _surface;

    /// <summary>Creates the renderer and attempts GL context setup via Skia's default GL loader.</summary>
    public SkiaGpuRenderer()
    {
        try
        {
            var gl = GRGlInterface.Create();
            _context = gl == null ? null : GRContext.Create(GRBackend.OpenGL, gl);
        }
        catch
        {
            _context = null;
        }
    }

    /// <summary>True when a GRContext was created (GPU rendering possible).</summary>
    public bool IsAvailable => _context != null;

    /// <summary>The live GPU context (for callers that need to coordinate swap/present).</summary>
    public GRContext? Context => _context;

    /// <summary>Stencil bits of the target framebuffer (default 8; adjust for exotic configs).</summary>
    public int StencilBits { get; set; } = 8;

    /// <summary>MSAA sample count (0 = none; 4 enables antialiased GPU rendering).</summary>
    public int SampleCount { get; set; }

    /// <inheritdoc />
    public ITextMetrics? TextMetrics => null; // GPU frames still measure text via a shared software engine

    // GPU frames need text metrics; delegate to a software engine instance (measure-only, cheap).
    readonly SkiaTextEngine _textEngine = new();

    /// <summary>Text metrics matching the GPU path (measurement always happens on CPU).</summary>
    public ITextMetrics TextEngine => _textEngine;

    ITextMetrics? IRenderer.TextMetrics => _textEngine;

    /// <inheritdoc />
    public ICanvas BeginFrame(int width, int height, IntPtr externalBuffer = 0, int rowBytes = 0, PixelFormat format = PixelFormat.Bgra8888)
    {
        if (_context == null)
            throw new InvalidOperationException(
                "GPU renderer unavailable: no OpenGL context could be created. Use SkiaRenderer (software) or enable a GL stack.");

        // Release the previous frame's surface; the default framebuffer is re-wrapped every frame.
        ReleaseFrame();

        var glInfo = new GRGlFramebufferInfo(0 /* default framebuffer */, SKColorType.Rgba8888.ToGlSizedFormat());
        _renderTarget = new GRBackendRenderTarget(width, height, SampleCount, StencilBits, glInfo);
        _surface = SKSurface.Create(_context, _renderTarget, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888)
            ?? throw new InvalidOperationException("SKSurface could not be created on the GPU render target.");

        return new SkiaCanvas(_surface.Canvas, _textEngine);
    }

    /// <inheritdoc />
    public void EndFrame()
    {
        // Submit the frame to the GPU; the window backend then swaps buffers.
        _surface?.Canvas.Flush();
        _context?.Flush();
        ReleaseFrame();
    }

    void ReleaseFrame()
    {
        _surface?.Dispose();
        _surface = null;
        _renderTarget?.Dispose();
        _renderTarget = null;
    }

    /// <summary>Decodes images on the CPU (unchanged semantics across renderers).</summary>
    public IImage? LoadImage(byte[] bytes)
    {
        var bitmap = SKBitmap.Decode(bytes);
        return bitmap == null ? null : new SkiaImage(bitmap);
    }

    /// <inheritdoc />
    public IImage? LoadImage(Stream stream)
    {
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return LoadImage(ms.ToArray());
    }

    /// <inheritdoc />
    public void Dispose() => ReleaseFrame();
}
