namespace SageUI;

/// <summary>An image widget that decodes PNG/JPEG bytes through the active renderer.</summary>
public class Image : Widget
{
    IImage? _source;
    byte[]? _pendingBytes;

    /// <summary>Creates an empty image widget.</summary>
    public Image() { }

    /// <summary>Creates an image from a file path (decoded immediately when an app is running).</summary>
    public Image(string path)
    {
        if (UiServices.Renderer != null) LoadFile(path);
        else _pendingBytes = null;
        _pendingPath = path;
    }

    string? _pendingPath;

    /// <summary>Creates an image from encoded PNG/JPEG bytes.</summary>
    public Image(byte[] bytes)
    {
        LoadBytes(bytes);
    }

    /// <summary>Creates an image from an already decoded backend image.</summary>
    public Image(IImage image) => _source = image;

    /// <summary>The decoded image source, or null when nothing is loaded.</summary>
    public IImage? Source => _source;

    /// <summary>How the image scales into its area (default <see cref="SageUI.ImageFit.Contain"/>).</summary>
    public ImageFit Fit { get; set; } = ImageFit.Contain;

    /// <summary>Loads the image from a file (PNG/JPEG).</summary>
    public Image LoadFile(string path)
    {
        _pendingPath = path;
        if (UiServices.Renderer is { } r && File.Exists(path))
            _source = r.LoadImage(File.ReadAllBytes(path));
        else
            _source = null;
        InvalidateLayout();
        return this;
    }

    /// <summary>Loads the image from encoded bytes.</summary>
    public Image LoadBytes(byte[] bytes)
    {
        _pendingBytes = bytes;
        _pendingPath = null;
        _source = UiServices.Renderer?.LoadImage(bytes);
        InvalidateLayout();
        return this;
    }

    /// <inheritdoc />
    protected internal override void OnAttached(Window window)
    {
        base.OnAttached(window);
        if (_source == null && _pendingPath is { } p) LoadFile(p);
        else if (_source == null && _pendingBytes is { } b) LoadBytes(b);
    }

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        var size = _source is { } img ? new Size(img.Width, img.Height) : new Size(64, 64);
        var w = double.IsNaN(Width) ? size.Width : Width;
        var h = double.IsNaN(Height) ? size.Height : Height;
        if (double.IsFinite(available.Width) && double.IsNaN(Width)) w = Math.Min(w, available.Width);
        if (double.IsFinite(available.Height) && double.IsNaN(Height)) h = Math.Min(h, available.Height);
        if (Fit is ImageFit.Contain or ImageFit.Cover && _source != null && w > 0 && h > 0)
        {
            // Adjust to aspect when only one dimension is fixed by the user.
            if (double.IsNaN(Width) && !double.IsNaN(Height))
                w = h * (_source.Width / Math.Max(1, _source.Height));
            else if (!double.IsNaN(Width) && double.IsNaN(Height))
                h = w * (_source.Height / Math.Max(1, _source.Width));
        }
        return new Size(Math.Max(0, w), Math.Max(0, h));
    }

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        var f = ContentFrame;
        if (_source is { } img && f.Width > 0 && f.Height > 0)
        {
            var dest = Fit switch
            {
                ImageFit.Stretch => f,
                ImageFit.Center => new Rect(f.Center.X - img.Width / 2, f.Center.Y - img.Height / 2, img.Width, img.Height),
                ImageFit.Contain or ImageFit.Cover => ComputeAspectRect(f, img.Width, img.Height, Fit == ImageFit.Cover),
                _ => f,
            };
            canvas.PushClip(f);
            canvas.DrawImage(img, dest, Fit);
            canvas.PopClip();
        }
        RenderChildren(canvas, theme);
    }

    static Rect ComputeAspectRect(Rect dest, double imgW, double imgH, bool cover)
    {
        if (imgW <= 0 || imgH <= 0) return dest;
        var scale = cover
            ? Math.Max(dest.Width / imgW, dest.Height / imgH)
            : Math.Min(dest.Width / imgW, dest.Height / imgH);
        var w = imgW * scale;
        var h = imgH * scale;
        return new Rect(dest.Center.X - w / 2, dest.Center.Y - h / 2, w, h);
    }
}
