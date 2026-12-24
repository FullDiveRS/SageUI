namespace SageUI;

/// <summary>
/// Classic dock layout: each child (in order) claims one edge of the remaining space based on its
/// <see cref="Widget.Dock"/> property; the last child fills whatever is left.
/// </summary>
public class DockPanel : Widget
{
    /// <summary>Creates an empty dock panel.</summary>
    public DockPanel() { }

    /// <summary>Creates a dock panel with the given children (each should set <see cref="Widget.Dock"/>).</summary>
    public DockPanel(params Widget[] children)
    {
        foreach (var c in children) AddChildCore(c);
    }

    /// <summary>Inner padding around all children.</summary>
    public Thickness Padding { get; set; } = Thickness.Zero;

    /// <summary>Gap between docked regions.</summary>
    public double Spacing { get; set; }

    /// <summary>Whether the last visible child fills the remaining space (default true).</summary>
    public bool LastChildFill { get; set; } = true;

    /// <summary>Background fill; null draws nothing.</summary>
    public Color? Background { get; set; }

    /// <summary>Corner radius; -1 uses the theme default.</summary>
    public double CornerRadius { get; set; } = -1;

    /// <summary>Adds a child and returns the dock panel for further chaining.</summary>
    public DockPanel Add(Widget child)
    {
        AddChildCore(child);
        return this;
    }

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        var avail = available.Deflate(Padding);
        var visible = Children.Where(c => c.IsVisible).ToList();
        double w = avail.Width, h = avail.Height;
        double neededW = 0, neededH = 0;
        var fill = LastChildFill && visible.Count > 0 ? visible[^1] : null;
        foreach (var child in visible)
        {
            if (child == fill) continue;
            var isHorizontal = child.Dock is Dock.Left or Dock.Right;
            child.Measure(new Size(isHorizontal ? double.PositiveInfinity : Math.Max(0, w), isHorizontal ? Math.Max(0, h) : double.PositiveInfinity));
            var d = child.DesiredSize;
            if (child.Dock == Dock.Left || child.Dock == Dock.Right)
            {
                neededW += d.Width + Spacing;
                w = Math.Max(0, w - d.Width - Spacing);
            }
            else
            {
                neededH += d.Height + Spacing;
                h = Math.Max(0, h - d.Height - Spacing);
            }
        }
        if (fill != null)
        {
            var rest = new Size(Math.Max(0, w), Math.Max(0, h));
            var finite = new Size(
                double.IsPositiveInfinity(avail.Width) ? double.PositiveInfinity : rest.Width,
                double.IsPositiveInfinity(avail.Height) ? double.PositiveInfinity : rest.Height);
            fill.Measure(finite);
            var fd = fill.DesiredSize;
            if (double.IsPositiveInfinity(avail.Width)) neededW += fd.Width + (visible.Count > 1 ? Spacing : 0);
            if (double.IsPositiveInfinity(avail.Height)) neededH += fd.Height + (visible.Count > 1 ? Spacing : 0);
        }
        double desiredW = double.IsPositiveInfinity(avail.Width) ? neededW + Padding.TotalWidth : avail.Width;
        double desiredH = double.IsPositiveInfinity(avail.Height) ? neededH + Padding.TotalHeight : avail.Height;
        return new Size(desiredW, desiredH).Inflate(Padding);
    }

    /// <inheritdoc />
    protected override void CoreArrange(Rect content)
    {
        var remaining = content.Deflate(Padding);
        var visible = Children.Where(c => c.IsVisible).ToList();
        var fill = LastChildFill && visible.Count > 0 ? visible[^1] : null;
        foreach (var child in visible)
        {
            if (child == fill) continue;
            Rect frame;
            switch (child.Dock)
            {
                case Dock.Left:
                    frame = LayoutAlign.ArrangeChild(child, new Rect(remaining.X, remaining.Y, Math.Min(child.DesiredSize.Width, remaining.Width), remaining.Height), child.DesiredSize);
                    var dx = frame.Width + Spacing;
                    remaining = new Rect(remaining.X + dx, remaining.Y, Math.Max(0, remaining.Width - dx), remaining.Height);
                    break;
                case Dock.Right:
                    var rw = Math.Min(child.DesiredSize.Width, remaining.Width);
                    frame = LayoutAlign.ArrangeChild(child, new Rect(remaining.Right - rw, remaining.Y, rw, remaining.Height), child.DesiredSize);
                    dx = frame.Width + Spacing;
                    remaining = new Rect(remaining.X, remaining.Y, Math.Max(0, remaining.Width - dx), remaining.Height);
                    break;
                case Dock.Top:
                    frame = LayoutAlign.ArrangeChild(child, new Rect(remaining.X, remaining.Y, remaining.Width, Math.Min(child.DesiredSize.Height, remaining.Height)), child.DesiredSize);
                    var dy = frame.Height + Spacing;
                    remaining = new Rect(remaining.X, remaining.Y + dy, remaining.Width, Math.Max(0, remaining.Height - dy));
                    break;
                default: // Bottom
                    var bh = Math.Min(child.DesiredSize.Height, remaining.Height);
                    frame = LayoutAlign.ArrangeChild(child, new Rect(remaining.X, remaining.Bottom - bh, remaining.Width, bh), child.DesiredSize);
                    dy = frame.Height + Spacing;
                    remaining = new Rect(remaining.X, remaining.Y, remaining.Width, Math.Max(0, remaining.Height - dy));
                    break;
            }
            child.Arrange(frame);
        }
        fill?.Arrange(remaining);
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
