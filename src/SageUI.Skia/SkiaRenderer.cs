using SkiaSharp;

namespace SageUI.Skia;

/// <summary>
/// SkiaSharp rendering backend: rasterizes frames into an internal or external pixel buffer,
/// decodes images and measures text. This is the default renderer of the SageUI package.
/// </summary>
public sealed class SkiaRenderer : IRenderer
{
    SKSurface? _surface;
    SKCanvas? _canvas;
    SKBitmap? _ownedBitmap;
    readonly SkiaTextEngine _engine = new();

    /// <inheritdoc />
    public ITextMetrics? TextMetrics => _engine;

    /// <inheritdoc />
    public ICanvas BeginFrame(int width, int height, IntPtr externalBuffer = 0, int rowBytes = 0, PixelFormat format = PixelFormat.Bgra8888)
    {
        ReleaseFrame();
        // Verified empirically against X11/Windows SDL surfaces:
        // SDL_PIXELFORMAT_ARGB8888 (uint 0xAARRGGBB) matches SKColorType.Rgba8888,
        // SDL_PIXELFORMAT_BGRA8888 matches SKColorType.Bgra8888.
        var colorType = format == PixelFormat.Argb8888 ? SKColorType.Rgba8888 : SKColorType.Bgra8888;
        if (externalBuffer != IntPtr.Zero)
        {
            var info = new SKImageInfo(width, height, colorType, SKAlphaType.Premul);
            var pixmap = new SKPixmap(info, externalBuffer, rowBytes > 0 ? rowBytes : width * 4);
            _surface = SKSurface.Create(pixmap);
        }
        else
        {
            // Own the pixels: surface draws straight into the bitmap, so snapshots see the frame.
            _ownedBitmap = new SKBitmap(width, height, colorType, SKAlphaType.Premul);
            var info = new SKImageInfo(width, height, colorType, SKAlphaType.Premul);
            var pixmap = new SKPixmap(info, _ownedBitmap.GetPixels(), _ownedBitmap.RowBytes);
            _surface = SKSurface.Create(pixmap);
        }
        _canvas = _surface.Canvas;
        return new SkiaCanvas(_canvas, _engine);
    }

    /// <summary>
    /// Begins a frame that draws into an existing bitmap (headless rendering and snapshots).
    /// Call <see cref="EndFrame"/> afterwards.
    /// </summary>
    public ICanvas BeginBitmapFrame(SKBitmap bitmap)
    {
        ReleaseFrame();
        _canvas = new SKCanvas(bitmap);
        return new SkiaCanvas(_canvas, _engine);
    }

    /// <summary>Snapshot of the last internal-bitmap frame, or null when the last frame used an external buffer.</summary>
    public SKBitmap? LastFrameBitmap => _ownedBitmap;

    void ReleaseFrame()
    {
        _canvas?.Flush();
        _canvas?.Dispose();
        _canvas = null;
        _surface?.Dispose();
        _surface = null;
        _ownedBitmap?.Dispose();
        _ownedBitmap = null;
    }

    /// <inheritdoc />
    public void EndFrame() => ReleaseFrame();

    /// <inheritdoc />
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
    public void Dispose() => EndFrame();
}

/// <summary>A decoded image backed by an SKBitmap.</summary>
public sealed class SkiaImage : IImage
{
    internal readonly SKBitmap Bitmap;

    /// <summary>Wraps an existing bitmap (also used by the headless snapshot path).</summary>
    public SkiaImage(SKBitmap bitmap) => Bitmap = bitmap;

    /// <inheritdoc />
    public double Width => Bitmap.Width;

    /// <inheritdoc />
    public double Height => Bitmap.Height;

    /// <inheritdoc />
    public byte[] EncodePng()
    {
        using var image = SKImage.FromBitmap(Bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}

/// <summary>
/// The ICanvas implementation over an SKCanvas. Applies the SageUI opacity multiplier to
/// every primitive and splits text into runs so missing glyphs fall back to system fonts
/// (e.g. CJK characters rendered with a CJK-capable typeface).
/// </summary>
internal sealed class SkiaCanvas : ICanvas
{
    readonly SKCanvas _canvas;
    readonly SkiaTextEngine _engine;
    double _opacity = 1;

    int _clipDepth;

    internal SkiaCanvas(SKCanvas canvas, SkiaTextEngine engine)
    {
        _canvas = canvas;
        _engine = engine;
    }

    SKPaint FillPaint(Color color)
    {
        var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Fill,
            Color = ApplyOpacity(color),
        };
        return paint;
    }

    SKColor ApplyOpacity(Color color)
    {
        var a = (byte)Math.Round(color.A * _opacity);
        return new SKColor(color.R, color.G, color.B, a);
    }

    static SKRect ToSkRect(Rect r) => new((float)r.X, (float)r.Y, (float)r.Right, (float)r.Bottom);

    static SKRoundRect RoundedRect(Rect rect, CornerRadius radius)
    {
        var rr = new SKRoundRect();
        rr.SetRectRadii(ToSkRect(rect),
        [
            new SKPoint((float)radius.TopLeft, (float)radius.TopLeft),
            new SKPoint((float)radius.TopRight, (float)radius.TopRight),
            new SKPoint((float)radius.BottomRight, (float)radius.BottomRight),
            new SKPoint((float)radius.BottomLeft, (float)radius.BottomLeft),
        ]);
        return rr;
    }

    /// <inheritdoc />
    public double Opacity
    {
        get => _opacity;
        set => _opacity = Math.Clamp(value, 0, 1);
    }

    /// <inheritdoc />
    public void Clear(Color color) => _canvas.Clear(ApplyOpacity(color));

    /// <inheritdoc />
    public void PushClip(Rect rect)
    {
        _clipDepth++;
        _canvas.Save();
        _canvas.ClipRect(ToSkRect(rect));
    }

    /// <inheritdoc />
    public void PopClip()
    {
        if (_clipDepth > 0)
        {
            _clipDepth--;
            _canvas.Restore();
        }
    }

    /// <inheritdoc />
    public void FillRect(Rect rect, Color color)
    {
        using var paint = FillPaint(color);
        _canvas.DrawRect(ToSkRect(rect), paint);
    }

    /// <inheritdoc />
    public void FillRoundedRect(Rect rect, CornerRadius radius, Color color)
    {
        using var paint = FillPaint(color);
        _canvas.DrawRoundRect(RoundedRect(rect, radius), paint);
    }

    /// <inheritdoc />
    public void StrokeRect(Rect rect, double strokeWidth, Color color)
    {
        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = (float)strokeWidth,
            Color = ApplyOpacity(color),
        };
        _canvas.DrawRect(ToSkRect(rect), paint);
    }

    /// <inheritdoc />
    public void StrokeRoundedRect(Rect rect, CornerRadius radius, double strokeWidth, Color color)
    {
        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = (float)strokeWidth,
            Color = ApplyOpacity(color),
        };
        _canvas.DrawRoundRect(RoundedRect(rect, radius), paint);
    }

    /// <inheritdoc />
    public void DrawLine(Point from, Point to, double strokeWidth, Color color)
    {
        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = (float)strokeWidth,
            StrokeCap = SKStrokeCap.Butt,
            Color = ApplyOpacity(color),
        };
        _canvas.DrawLine((float)from.X, (float)from.Y, (float)to.X, (float)to.Y, paint);
    }

    /// <inheritdoc />
    public void DrawText(string text, Point origin, Font font, Color color)
    {
        // origin is the top-left of the text box; Skia wants the baseline (ascent is negative).
        var baseline = origin.Y - _engine.Ascent(font);
        var x = origin.X;
        foreach (var (run, typeface) in _engine.SplitRuns(text, font))
        {
            using var paint = _engine.CreatePaint(font, color, _opacity, typeface);
            _canvas.DrawText(run, (float)x, (float)baseline, paint);
            x += _engine.MeasureWidth(run, font, typeface);
        }
    }

    /// <inheritdoc />
    public void DrawText(string text, Rect area, Font font, Color color, TextAlignment align = TextAlignment.Start,
        bool ellipsize = true, bool multiline = false)
    {
        if (!multiline)
        {
            var shown = ellipsize ? _engine.Ellipsize(text, font, area.Width) : text;
            var w = _engine.MeasureWidth(shown, font);
            var x = align switch
            {
                TextAlignment.Center => area.X + (area.Width - w) / 2,
                TextAlignment.End => area.Right - w,
                _ => area.X,
            };
            var lh = _engine.MeasureLineHeight(font);
            DrawText(shown, new Point(x, area.Y + (area.Height - lh) / 2), font, color);
        }
        else
        {
            var metrics = UiServices.TextMetrics;
            var lines = metrics != null
                ? TextLayout.Wrap(text, font, area.Width, metrics, wrap: true)
                : [new TextLayout.Line(0, text.Length, _engine.MeasureWidth(text, font))];
            var lh = _engine.MeasureLineHeight(font);
            var y = area.Y;
            foreach (var line in lines)
            {
                if (y + lh > area.Bottom + 0.5) break;
                var segment = text.Substring(line.Start, line.Length);
                var w = _engine.MeasureWidth(segment, font);
                var x = align switch
                {
                    TextAlignment.Center => area.X + (area.Width - w) / 2,
                    TextAlignment.End => area.Right - w,
                    _ => area.X,
                };
                DrawText(segment, new Point(x, y), font, color);
                y += lh;
            }
        }
    }

    /// <inheritdoc />
    public Size MeasureText(string text, Font font, bool multiline = false)
    {
        if (!multiline)
            return new Size(_engine.MeasureWidth(text, font), _engine.MeasureLineHeight(font));
        var segments = text.Split('\n');
        double w = 0;
        foreach (var s in segments) w = Math.Max(w, _engine.MeasureWidth(s, font));
        return new Size(w, _engine.MeasureLineHeight(font) * segments.Length);
    }

    /// <inheritdoc />
    public void DrawImage(IImage image, Rect dest, ImageFit fit = ImageFit.Stretch)
    {
        if (image is not SkiaImage img) return;
        var target = fit switch
        {
            ImageFit.Contain or ImageFit.Cover when img.Width > 0 && img.Height > 0 => AspectRect(dest, img.Width, img.Height, fit == ImageFit.Cover),
            _ => dest,
        };
        _canvas.Save();
        _canvas.ClipRect(ToSkRect(dest));
        using var paint = new SKPaint { IsAntialias = true, FilterQuality = SKFilterQuality.Medium };
        _canvas.DrawBitmap(img.Bitmap, ToSkRect(target), paint);
        _canvas.Restore();
    }

    static Rect AspectRect(Rect dest, double imgW, double imgH, bool cover)
    {
        var scale = cover
            ? Math.Max(dest.Width / imgW, dest.Height / imgH)
            : Math.Min(dest.Width / imgW, dest.Height / imgH);
        var w = imgW * scale;
        var h = imgH * scale;
        return new Rect(dest.Center.X - w / 2, dest.Center.Y - h / 2, w, h);
    }

    /// <inheritdoc />
    public void Dispose() { }
}
