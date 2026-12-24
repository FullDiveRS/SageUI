using System.Globalization;

namespace SageUI;

/// <summary>A point in UI coordinates. Origin (0,0) is the top-left corner of the window.</summary>
public readonly record struct Point(double X, double Y)
{
    /// <summary>The point (0, 0).</summary>
    public static Point Zero => default;

    /// <summary>Distance between this point and another.</summary>
    public double DistanceTo(Point other)
    {
        var dx = X - other.X; var dy = Y - other.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Returns a point offset by the given deltas.</summary>
    public Point Offset(double dx, double dy) => new(X + dx, Y + dy);

    /// <summary>Returns a point offset by the given size.</summary>
    public Point Offset(Size s) => new(X + s.Width, Y + s.Height);

    /// <inheritdoc />
    public override string ToString() => $"({X.ToString("0.##", CultureInfo.InvariantCulture)}, {Y.ToString("0.##", CultureInfo.InvariantCulture)})";
}

/// <summary>A width/height pair in UI coordinates.</summary>
public readonly record struct Size(double Width, double Height)
{
    /// <summary>A size of zero.</summary>
    public static Size Empty => default;

    /// <summary>A size of infinite width and height, used to mean "as large as desired".</summary>
    public static Size Infinity => new(double.PositiveInfinity, double.PositiveInfinity);

    /// <summary>True when either dimension is zero or negative.</summary>
    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>Clamps this size between the given minimum and maximum sizes.</summary>
    public Size Constrain(Size min, Size max) => new(Math.Clamp(Width, min.Width, max.Width), Math.Clamp(Height, min.Height, max.Height));

    /// <summary>Subtracts the given thickness, never returning negative dimensions.</summary>
    public Size Deflate(Thickness t) => new(Math.Max(0, Width - t.TotalWidth), Math.Max(0, Height - t.TotalHeight));

    /// <summary>Adds the given thickness.</summary>
    public Size Inflate(Thickness t) => new(Width + t.TotalWidth, Height + t.TotalHeight);

    /// <summary>Returns the same size with the width replaced.</summary>
    public Size WithWidth(double w) => new(w, Height);

    /// <summary>Returns the same size with the height replaced.</summary>
    public Size WithHeight(double h) => new(Width, h);

    /// <inheritdoc />
    public override string ToString() => $"{Width.ToString("0.##", CultureInfo.InvariantCulture)}×{Height.ToString("0.##", CultureInfo.InvariantCulture)}";
}

/// <summary>A rectangle in UI coordinates. Width and height may not be negative.</summary>
public readonly record struct Rect(double X, double Y, double Width, double Height)
{
    /// <summary>An empty rectangle at the origin.</summary>
    public static Rect Empty => default;

    /// <summary>Left edge (same as <see cref="X"/>).</summary>
    public double Left => X;

    /// <summary>Top edge (same as <see cref="Y"/>).</summary>
    public double Top => Y;

    /// <summary>X coordinate of the right edge.</summary>
    public double Right => X + Width;

    /// <summary>Y coordinate of the bottom edge.</summary>
    public double Bottom => Y + Height;

    /// <summary>Center point of the rectangle.</summary>
    public Point Center => new(X + Width / 2, Y + Height / 2);

    /// <summary>The width/height as a <see cref="Size"/>.</summary>
    public Size Size => new(Width, Height);

    /// <summary>Top-left corner.</summary>
    public Point TopLeft => new(X, Y);

    /// <summary>True when the point is inside the rectangle (edges included on the top-left, excluded bottom-right).</summary>
    public bool Contains(Point p) => p.X >= X && p.X < Right && p.Y >= Y && p.Y < Bottom;

    /// <summary>True when the point is inside the rectangle.</summary>
    public bool Contains(double x, double y) => Contains(new Point(x, y));

    /// <summary>Shrinks the rectangle by the given thickness (never negative).</summary>
    public Rect Deflate(Thickness t) => new(
        X + t.Left,
        Y + t.Top,
        Math.Max(0, Width - t.TotalWidth),
        Math.Max(0, Height - t.TotalHeight));

    /// <summary>Grows the rectangle by the given thickness.</summary>
    public Rect Inflate(Thickness t) => new(X - t.Left, Y - t.Top, Width + t.TotalWidth, Height + t.TotalHeight);

    /// <summary>Returns the rectangle moved by the given deltas.</summary>
    public Rect Offset(double dx, double dy) => new(X + dx, Y + dy, Width, Height);

    /// <summary>Returns the rectangle moved by the given point.</summary>
    public Rect Offset(Point p) => Offset(p.X, p.Y);

    /// <summary>The overlapping region of two rectangles, or <see cref="Empty"/> if they do not overlap.</summary>
    public Rect Intersect(Rect r)
    {
        var l = Math.Max(X, r.X); var t = Math.Max(Y, r.Y);
        var rt = Math.Min(Right, r.Right); var b = Math.Min(Bottom, r.Bottom);
        return rt <= l || b <= t ? Empty : new Rect(l, t, rt - l, b - t);
    }

    /// <summary>True when the two rectangles share any area.</summary>
    public bool Intersects(Rect r) => X < r.Right && Right > r.X && Y < r.Bottom && Bottom > r.Y;

    /// <summary>The smallest rectangle containing both rectangles.</summary>
    public Rect Union(Rect r)
    {
        if (Width <= 0 || Height <= 0) return r;
        if (r.Width <= 0 || r.Height <= 0) return this;
        var l = Math.Min(X, r.X); var t = Math.Min(Y, r.Y);
        return new Rect(l, t, Math.Max(Right, r.Right) - l, Math.Max(Bottom, r.Bottom) - t);
    }

    /// <summary>Builds the rectangle spanning two corner points.</summary>
    public static Rect FromPoints(Point a, Point b) =>
        new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    /// <inheritdoc />
    public override string ToString() => $"[{X.ToString("0.##", CultureInfo.InvariantCulture)}, {Y.ToString("0.##", CultureInfo.InvariantCulture)} {Width.ToString("0.##", CultureInfo.InvariantCulture)}×{Height.ToString("0.##", CultureInfo.InvariantCulture)}]";
}

/// <summary>Spacing or insets applied on all four sides of a box.</summary>
public readonly record struct Thickness(double Left, double Top, double Right, double Bottom)
{
    /// <summary>No spacing on any side.</summary>
    public static Thickness Zero => default;

    /// <summary>The same thickness on all four sides.</summary>
    public static Thickness All(double v) => new(v, v, v, v);

    /// <summary>Horizontal thickness only (left and right).</summary>
    public static Thickness Horizontal(double h) => new(h, 0, h, 0);

    /// <summary>Vertical thickness only (top and bottom).</summary>
    public static Thickness Vertical(double v) => new(0, v, 0, v);

    /// <summary>Left plus right.</summary>
    public double TotalWidth => Left + Right;

    /// <summary>Top plus bottom.</summary>
    public double TotalHeight => Top + Bottom;

    /// <summary>Builds a thickness from (horizontal, vertical).</summary>
    public static Thickness Hv(double horizontal, double vertical) => new(horizontal, vertical, horizontal, vertical);
}

/// <summary>Rounded-corner radii for each corner of a box.</summary>
public readonly record struct CornerRadius(double TopLeft, double TopRight, double BottomRight, double BottomLeft)
{
    /// <summary>The same radius on all four corners.</summary>
    public static CornerRadius All(double v) => new(v, v, v, v);

    /// <summary>Allows writing <c>new CornerRadius(6)</c> as shorthand for a uniform radius.</summary>
    public static implicit operator CornerRadius(double v) => All(v);
}

/// <summary>Direction of a stack or slider.</summary>
public enum Orientation { Horizontal, Vertical }

/// <summary>Horizontal placement of a child inside its layout slot.</summary>
public enum HorizontalAlignment { Left, Center, Right, Stretch }

/// <summary>Vertical placement of a child inside its layout slot.</summary>
public enum VerticalAlignment { Top, Center, Bottom, Stretch }

/// <summary>Edge a child docks to inside a <see cref="DockPanel"/>.</summary>
public enum Dock { Left, Top, Right, Bottom }

/// <summary>Text alignment inside its available area.</summary>
public enum TextAlignment { Start, Center, End }

/// <summary>How an image is scaled into its destination rectangle.</summary>
public enum ImageFit { Stretch, Contain, Cover, Center }

/// <summary>Unit used by a <see cref="GridLength"/>.</summary>
public enum GridUnitType { Fixed, Star, Auto }

/// <summary>Column or row size in a <see cref="Grid"/>: fixed pixels, a weighted share of the leftover space, or auto-sized to content.</summary>
public readonly record struct GridLength(double Value, GridUnitType Type)
{
    /// <summary>Sized to fit the content.</summary>
    public static GridLength Auto => new(0, GridUnitType.Auto);

    /// <summary>A weighted share of the leftover space.</summary>
    public static GridLength Star(double weight = 1) => new(Math.Max(0.0001, weight), GridUnitType.Star);

    /// <summary>An exact number of pixels.</summary>
    public static GridLength Fixed(double pixels) => new(Math.Max(0, pixels), GridUnitType.Fixed);

    /// <summary>Converts a number of pixels into a fixed grid length.</summary>
    public static implicit operator GridLength(double pixels) => Fixed(pixels);

    /// <summary>Parses grid length shorthand: <c>"*"</c>, <c>"2*"</c>, <c>"120"</c>, <c>"Auto"</c>, <c>"45%"</c>.</summary>
    public static GridLength Parse(string text)
    {
        text = text.Trim();
        if (text.Length == 0 || text == "*") return Star(1);
        if (text.EndsWith("*")) return Star(double.Parse(text[..^1].Trim(), CultureInfo.InvariantCulture));
        if (text.EndsWith("%")) return Star(Math.Max(0, double.Parse(text[..^1].Trim(), CultureInfo.InvariantCulture)) / 100.0);
        if (text.Equals("Auto", StringComparison.OrdinalIgnoreCase)) return Auto;
        return Fixed(double.Parse(text, CultureInfo.InvariantCulture));
    }
}

/// <summary>A column definition of a <see cref="Grid"/>.</summary>
public sealed class ColumnDefinition
{
    /// <summary>Creates a column with the given grid length.</summary>
    public ColumnDefinition(GridLength length) => Length = length;

    /// <summary>Size rule of this column.</summary>
    public GridLength Length { get; set; }

    /// <summary>X offset of the column inside the grid, set during layout.</summary>
    public double Offset { get; internal set; }

    /// <summary>Computed pixel width of the column, set during layout.</summary>
    public double ActualSize { get; internal set; }
}

/// <summary>A row definition of a <see cref="Grid"/>.</summary>
public sealed class RowDefinition
{
    /// <summary>Creates a row with the given grid length.</summary>
    public RowDefinition(GridLength length) => Length = length;

    /// <summary>Size rule of this row.</summary>
    public GridLength Length { get; set; }

    /// <summary>Y offset of the row inside the grid, set during layout.</summary>
    public double Offset { get; internal set; }

    /// <summary>Computed pixel height of the row, set during layout.</summary>
    public double ActualSize { get; internal set; }
}
