namespace SageUI;

/// <summary>
/// Lays children out in a single row or column with an optional gap. Children with a positive
/// <see cref="Widget.Flex"/> weight share the leftover main-axis space proportionally.
/// </summary>
public class StackPanel : Widget
{
    /// <summary>Creates an empty stack.</summary>
    public StackPanel(Orientation orientation = Orientation.Vertical, double spacing = 0)
    {
        Orientation = orientation;
        Spacing = spacing;
    }

    /// <summary>Creates a stack with the given children.</summary>
    public StackPanel(Orientation orientation, double spacing, params Widget[] children) : this(orientation, spacing)
    {
        foreach (var c in children) AddChildCore(c);
    }

    /// <summary>Direction of the stack.</summary>
    public Orientation Orientation { get; set; }

    /// <summary>Gap between children in pixels.</summary>
    public double Spacing { get; set; }

    /// <summary>Inner padding around all children.</summary>
    public Thickness Padding { get; set; } = Thickness.Zero;

    /// <summary>Background fill; null draws nothing.</summary>
    public Color? Background { get; set; }

    /// <summary>Corner radius; -1 uses the theme default.</summary>
    public double CornerRadius { get; set; } = -1;

    /// <summary>Adds a child and returns the stack for further chaining.</summary>
    public StackPanel Add(Widget child)
    {
        AddChildCore(child);
        return this;
    }

    bool Horizontal => Orientation == Orientation.Horizontal;

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        var avail = available.Deflate(Padding);
        double mainAvail = Horizontal ? avail.Width : avail.Height;
        double crossAvail = Horizontal ? avail.Height : avail.Width;

        var visible = Children.Where(c => c.IsVisible).ToList();
        double mainUsed = 0, flexWeight = 0, cross = 0;
        foreach (var child in visible)
        {
            var cAvail = new Size(
                Horizontal ? double.PositiveInfinity : crossAvail,
                Horizontal ? crossAvail : double.PositiveInfinity);
            child.Measure(cAvail);
            if (child.Flex > 0)
            {
                flexWeight += child.Flex;
                // flexible children measured again below with their share
            }
            else
            {
                mainUsed += Horizontal ? child.DesiredSize.Width : child.DesiredSize.Height;
            }
            cross = Math.Max(cross, Horizontal ? child.DesiredSize.Height : child.DesiredSize.Width);
        }

        mainUsed += Math.Max(0, visible.Count - 1) * Spacing;

        // Distribute leftover space among flexible children.
        if (flexWeight > 0 && !double.IsPositiveInfinity(mainAvail))
        {
            var leftover = Math.Max(0, mainAvail - mainUsed);
            foreach (var child in visible)
            {
                if (child.Flex <= 0) continue;
                var share = leftover * (child.Flex / flexWeight);
                var cAvail = new Size(
                    Horizontal ? share : crossAvail,
                    Horizontal ? crossAvail : share);
                child.Measure(cAvail);
                mainUsed += Horizontal ? child.DesiredSize.Width : child.DesiredSize.Height;
            }
            // Recompute cross maximum including resized flexible children.
            foreach (var child in visible)
                cross = Math.Max(cross, Horizontal ? child.DesiredSize.Height : child.DesiredSize.Width);
        }

        // A stretching child (without an explicit fixed size) takes the whole cross axis when space is known.
        if (!double.IsPositiveInfinity(crossAvail) && visible.Any(c => Horizontal
            ? c.VerticalAlignment == VerticalAlignment.Stretch && double.IsNaN(c.Height)
            : c.HorizontalAlignment == HorizontalAlignment.Stretch && double.IsNaN(c.Width)))
            cross = crossAvail;

        double main = double.IsPositiveInfinity(mainAvail) ? mainUsed : Math.Min(mainUsed, mainAvail);
        double crossSize = double.IsPositiveInfinity(crossAvail) ? cross : Math.Min(Math.Max(cross, 0), crossAvail);

        var desired = Horizontal ? new Size(main, crossSize) : new Size(crossSize, main);
        return desired.Inflate(Padding);
    }

    /// <inheritdoc />
    protected override void CoreArrange(Rect content)
    {
        var slot = content.Deflate(Padding);
        double mainAvail = Horizontal ? slot.Width : slot.Height;
        double crossAvail = Horizontal ? slot.Height : slot.Width;

        var visible = Children.Where(c => c.IsVisible).ToList();
        double flexWeight = visible.Where(c => c.IsVisible && c.Flex > 0).Sum(c => c.Flex);
        double natural = 0;
        foreach (var child in visible)
        {
            if (child.Flex > 0) continue;
            natural += Horizontal ? child.DesiredSize.Width : child.DesiredSize.Height;
        }
        natural += Math.Max(0, visible.Count - 1) * Spacing;
        double leftover = Math.Max(0, mainAvail - natural);

        var origin = Horizontal ? slot.X : slot.Y;
        foreach (var child in visible)
        {
            double mainSize;
            if (child.Flex > 0 && flexWeight > 0 && !double.IsPositiveInfinity(mainAvail))
                mainSize = leftover * (child.Flex / flexWeight);
            else
                mainSize = Horizontal ? child.DesiredSize.Width : child.DesiredSize.Height;

            var m = child.Margin;
            double crossSize;
            Rect frame;
            if (Horizontal)
            {
                crossSize = child.VerticalAlignment == VerticalAlignment.Stretch && double.IsNaN(child.Height)
                    ? Math.Max(0, crossAvail)
                    : Math.Max(0, Math.Min(child.DesiredSize.Deflate(m).Height, crossAvail));
                var y = child.VerticalAlignment switch
                {
                    VerticalAlignment.Top => slot.Y + m.Top,
                    VerticalAlignment.Bottom => slot.Bottom - m.Bottom - crossSize,
                    VerticalAlignment.Center => slot.Y + m.Top + (crossAvail - crossSize - m.TotalHeight) / 2,
                    _ => slot.Y + m.Top,
                };
                frame = new Rect(origin + m.Left, y, Math.Max(0, mainSize - m.TotalWidth), crossSize);
                origin += mainSize + Spacing;
            }
            else
            {
                crossSize = child.HorizontalAlignment == HorizontalAlignment.Stretch && double.IsNaN(child.Width)
                    ? Math.Max(0, crossAvail)
                    : Math.Max(0, Math.Min(child.DesiredSize.Deflate(m).Width, crossAvail));
                var x = child.HorizontalAlignment switch
                {
                    HorizontalAlignment.Left => slot.X + m.Left,
                    HorizontalAlignment.Right => slot.Right - m.Right - crossSize,
                    HorizontalAlignment.Center => slot.X + m.Left + (crossAvail - crossSize - m.TotalWidth) / 2,
                    _ => slot.X + m.Left,
                };
                frame = new Rect(x, origin + m.Top, crossSize, Math.Max(0, mainSize - m.TotalHeight));
                origin += mainSize + Spacing;
            }
            child.Arrange(frame);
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

/// <summary>Convenience vertical stack factory.</summary>
public static partial class Ui
{
    /// <summary>Creates a vertical stack with the theme spacing and the given children.</summary>
    public static StackPanel VStack(params Widget[] children) => new(Orientation.Vertical, 8, children);

    /// <summary>Creates a vertical stack with an explicit spacing.</summary>
    public static StackPanel VStack(double spacing, params Widget[] children) => new(Orientation.Vertical, spacing, children);

    /// <summary>Creates a horizontal stack with the theme spacing and the given children.</summary>
    public static StackPanel HStack(params Widget[] children) => new(Orientation.Horizontal, 8, children);

    /// <summary>Creates a horizontal stack with an explicit spacing.</summary>
    public static StackPanel HStack(double spacing, params Widget[] children) => new(Orientation.Horizontal, spacing, children);
}
