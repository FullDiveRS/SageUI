namespace SageUI;

/// <summary>Shared alignment math used by layout containers.</summary>
internal static class LayoutAlign
{
    /// <summary>
    /// Computes the arrange frame for a child inside a slot, honoring its alignments and margin.
    /// <paramref name="desired"/> is the child's DesiredSize (margin included); stretch sizes fill the slot.
    /// </summary>
    public static Rect ArrangeChild(Widget child, Rect slot, Size desired)
    {
        var inner = slot.Deflate(child.Margin);
        var size = desired.Deflate(child.Margin);
        // Explicit Width/Height win over Stretch (WPF-style semantics).
        var w = child.HorizontalAlignment == HorizontalAlignment.Stretch && double.IsNaN(child.Width)
            ? Math.Max(0, inner.Width)
            : Math.Min(size.Width, inner.Width);
        var h = child.VerticalAlignment == VerticalAlignment.Stretch && double.IsNaN(child.Height)
            ? Math.Max(0, inner.Height)
            : Math.Min(size.Height, inner.Height);
        var x = child.HorizontalAlignment switch
        {
            HorizontalAlignment.Left => inner.Left,
            HorizontalAlignment.Right => inner.Right - w,
            HorizontalAlignment.Center => inner.Left + (inner.Width - w) / 2,
            _ => inner.Left,
        };
        var y = child.VerticalAlignment switch
        {
            VerticalAlignment.Top => inner.Top,
            VerticalAlignment.Bottom => inner.Bottom - h,
            VerticalAlignment.Center => inner.Top + (inner.Height - h) / 2,
            _ => inner.Top,
        };
        return new Rect(x, y, w, h);
    }
}

/// <summary>
/// Free-form container. Children are either absolutely positioned (see <see cref="Widget.At"/>)
/// or aligned inside the panel's content area according to their alignment properties.
/// </summary>
public class Panel : Widget
{
    /// <summary>Creates an empty panel.</summary>
    public Panel() { }

    /// <summary>Creates a panel with the given children.</summary>
    public Panel(params Widget[] children)
    {
        foreach (var c in children) AddChildCore(c);
    }

    /// <summary>Background fill color; null draws nothing.</summary>
    public Color? Background { get; set; }

    /// <summary>Corner radius; -1 uses the theme default.</summary>
    public double CornerRadius { get; set; } = -1;

    /// <summary>Inner padding applied to all children.</summary>
    public Thickness Padding { get; set; } = Thickness.Zero;

    /// <summary>Adds a child and returns the panel for further chaining.</summary>
    public Panel Add(Widget child)
    {
        AddChildCore(child);
        return this;
    }

    /// <summary>Adds a child at an absolute position (relative to the content area) and returns the panel.</summary>
    public Panel Add(Widget child, double x, double y)
    {
        child.At(x, y);
        AddChildCore(child);
        return this;
    }

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        var slot = available.Deflate(Padding);
        double w = 0, h = 0;
        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;
            if (child.AbsolutePosition is { } pos)
            {
                child.Measure(Size.Infinity);
                w = Math.Max(w, pos.X + child.DesiredSize.Width);
                h = Math.Max(h, pos.Y + child.DesiredSize.Height);
            }
            else
            {
                child.Measure(slot);
                w = Math.Max(w, child.DesiredSize.Width);
                h = Math.Max(h, child.DesiredSize.Height);
            }
        }
        return new Size(w + Padding.TotalWidth, h + Padding.TotalHeight);
    }

    /// <inheritdoc />
    protected override void CoreArrange(Rect content)
    {
        var slot = content.Deflate(Padding);
        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;
            if (child.AbsolutePosition is { } pos)
            {
                var m = child.Margin;
                var size = child.DesiredSize.Deflate(m);
                child.Arrange(new Rect(slot.X + pos.X + m.Left, slot.Y + pos.Y + m.Top, size.Width, size.Height));
            }
            else
            {
                child.Arrange(LayoutAlign.ArrangeChild(child, slot, child.DesiredSize));
            }
        }
    }

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        if (Background is { } bg)
        {
            var r = CornerRadius < 0 ? theme.CornerRadius : CornerRadius;
            canvas.FillRoundedRect(ContentFrame, r, bg);
        }
        RenderChildren(canvas, theme);
    }
}

/// <summary>Flexible empty space inside stacks; give it a <see cref="Widget.Flex"/> weight (default 1).</summary>
public class Spacer : Widget
{
    /// <summary>Creates a spacer with the given flex weight.</summary>
    public Spacer(double flex = 1) => Flex = flex;

    /// <summary>Creates a spacer with a fixed size (no flex).</summary>
    public static Spacer Fixed(double width, double height) => new(0) { Width = width, Height = height };

    /// <inheritdoc />
    // Zero desired size: flexible spacers receive their share of leftover space at arrange
    // time, and reporting the available size here would poison stacks measured unbounded.
    protected override Size CoreMeasure(Size available) => Size.Empty;
}

/// <summary>A thin divider line, drawn across the full available size.</summary>
public class Separator : Widget
{
    /// <summary>Creates a separator (horizontal by default).</summary>
    public Separator(Orientation orientation = Orientation.Horizontal) => Orientation = orientation;

    /// <summary>Direction of the line.</summary>
    public Orientation Orientation { get; set; }

    /// <summary>Line color; null uses the theme border.</summary>
    public Color? LineColor { get; set; }

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available) =>
        Orientation == Orientation.Horizontal ? new Size(available.Width, 1) : new Size(1, available.Height);

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        var f = ContentFrame;
        var c = LineColor ?? theme.Border;
        if (Orientation == Orientation.Horizontal)
            canvas.DrawLine(new Point(f.Left, f.Top), new Point(f.Right, f.Top), 1, c);
        else
            canvas.DrawLine(new Point(f.Left, f.Top), new Point(f.Left, f.Bottom), 1, c);
    }
}
