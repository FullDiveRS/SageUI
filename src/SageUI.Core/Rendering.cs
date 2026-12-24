namespace SageUI;

/// <summary>Font weight for text rendering.</summary>
public enum FontWeight
{
    /// <summary>Regular weight.</summary>
    Normal,
    /// <summary>Medium weight (falls back to normal when unavailable).</summary>
    Medium,
    /// <summary>Semi-bold (falls back to bold when unavailable).</summary>
    SemiBold,
    /// <summary>Bold.</summary>
    Bold,
}

/// <summary>A font request: size in UI pixels and a weight. Family comes from the active <see cref="Theme"/>.</summary>
public readonly record struct Font(double Size, FontWeight Weight = FontWeight.Normal)
{
    /// <summary>Unspecified font — controls use the theme's default.</summary>
    public static Font Inherit => default;

    /// <summary>True when the size was not specified (NaN), meaning "use theme default".</summary>
    public bool IsInherited => double.IsNaN(Size);

    /// <summary>Returns a copy of this font scaled by the given factor.</summary>
    public Font Scale(double factor) => new(double.IsNaN(Size) ? Size : Size * factor, Weight);
}

/// <summary>A decoded image that can be drawn into a canvas.</summary>
public interface IImage
{
    /// <summary>Width in pixels.</summary>
    double Width { get; }

    /// <summary>Height in pixels.</summary>
    double Height { get; }

    /// <summary>Encodes the image as PNG bytes.</summary>
    byte[] EncodePng();
}

/// <summary>Text measuring service used by layout code outside of rendering.</summary>
public interface ITextMetrics
{
    /// <summary>The resolved font family actually used for rendering (for diagnostics).</summary>
    string FontFamily { get; }

    /// <summary>Width of a single line of text, without wrapping.</summary>
    double MeasureWidth(string text, Font font);

    /// <summary>Height of a single line of text (the line height).</summary>
    double MeasureLineHeight(Font font);

    /// <summary>Measures text; when <paramref name="multiline"/> is set, honors newlines only (wrapping is done by <see cref="TextLayout"/>).</summary>
    Size Measure(string text, Font font, bool multiline = false);
}

/// <summary>Passive drawing surface for a single frame. All coordinates are in window pixels.</summary>
public interface ICanvas : IDisposable
{
    /// <summary>Global opacity multiplier applied to all drawing until reset (1 = fully opaque).</summary>
    double Opacity { get; set; }

    /// <summary>Fills the entire canvas with the color.</summary>
    void Clear(Color color);

    /// <summary>Restricts all subsequent drawing to the given rectangle until <see cref="PopClip"/>.</summary>
    void PushClip(Rect rect);

    /// <summary>Removes the most recent clip pushed with <see cref="PushClip"/>.</summary>
    void PopClip();

    /// <summary>Fills a rectangle.</summary>
    void FillRect(Rect rect, Color color);

    /// <summary>Fills a rectangle with rounded corners.</summary>
    void FillRoundedRect(Rect rect, CornerRadius radius, Color color);

    /// <summary>Draws a 1-pixel-wide rectangle border.</summary>
    void StrokeRect(Rect rect, double strokeWidth, Color color);

    /// <summary>Draws the border of a rounded rectangle.</summary>
    void StrokeRoundedRect(Rect rect, CornerRadius radius, double strokeWidth, Color color);

    /// <summary>Draws a straight line between two points.</summary>
    void DrawLine(Point from, Point to, double strokeWidth, Color color);

    /// <summary>Draws a single line of text with its top-left corner at <paramref name="origin"/>.</summary>
    void DrawText(string text, Point origin, Font font, Color color);

    /// <summary>Draws text inside an area with alignment, optional ellipsis truncation and optional multi-line wrapping.</summary>
    void DrawText(string text, Rect area, Font font, Color color, TextAlignment align = TextAlignment.Start,
        bool ellipsize = true, bool multiline = false);

    /// <summary>Measures text; when <paramref name="multiline"/> is true, wraps at newlines only.</summary>
    Size MeasureText(string text, Font font, bool multiline = false);

    /// <summary>Draws an image scaled into the destination rectangle.</summary>
    void DrawImage(IImage image, Rect dest, ImageFit fit = ImageFit.Stretch);
}

/// <summary>Byte layout of an external pixel buffer (window back buffers differ by platform).</summary>
public enum PixelFormat
{
    /// <summary>Bytes R,G,B,A (SDL_PIXELFORMAT_BGRA8888, the common X11/Windows format).</summary>
    Bgra8888,
    /// <summary>Bytes B,G,R,A (SDL_PIXELFORMAT_ARGB8888).</summary>
    Argb8888,
}

/// <summary>
/// Rendering engine. Produces canvases for frames — either into an external pixel buffer
/// owned by a window backend, or into an internal bitmap (snapshots, headless rendering).
/// </summary>
public interface IRenderer : IDisposable
{
    /// <summary>Text measurement engine matching this renderer's fonts, or null.</summary>
    ITextMetrics? TextMetrics { get; }

    /// <summary>Begins a frame of the given size. Pass a non-zero <paramref name="externalBuffer"/> to draw into a
    /// backend-owned pixel buffer (row stride in bytes via <paramref name="rowBytes"/>, defaults to width×4).</summary>
    ICanvas BeginFrame(int width, int height, IntPtr externalBuffer = 0, int rowBytes = 0, PixelFormat format = PixelFormat.Bgra8888);

    /// <summary>Ends the current frame and releases the canvas.</summary>
    void EndFrame();

    /// <summary>Decodes an image from encoded bytes (PNG or JPEG).</summary>
    IImage? LoadImage(byte[] bytes);

    /// <summary>Decodes an image from a stream of encoded bytes (PNG or JPEG).</summary>
    IImage? LoadImage(Stream stream);
}

/// <summary>A surface a window's content is drawn into, provided by a window backend.</summary>
public interface IRenderTarget
{
    /// <summary>Draws one frame and presents it.</summary>
    void Render(Size size, Action<ICanvas> draw);

    /// <summary>Captures the last rendered frame as an image, or null when nothing was rendered yet.</summary>
    IImage? Snapshot();
}
