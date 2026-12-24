namespace SageUI;

/// <summary>
/// Clips and scrolls a single content widget. Vertical scrolling is enabled by default;
/// the mouse wheel scrolls, and a draggable scrollbar appears when content overflows.
/// </summary>
public class ScrollViewer : Widget
{
    Widget? _content;
    double _scrollX, _scrollY;
    Rect _viewport;                 // content clip rect (window coords), set during arrange
    Rect _vThumb = Rect.Empty, _hThumb = Rect.Empty;
    bool _showV, _showH;
    bool _draggingV, _draggingH;
    double _dragStartPos, _dragStartScroll;
    const double ScrollbarThickness = 8;
    const double WheelStep = 48;

    /// <summary>Creates an empty scroll viewer; set <see cref="Content"/> afterwards.</summary>
    public ScrollViewer() { }

    /// <summary>Creates a scroll viewer wrapping the given widget.</summary>
    public ScrollViewer(Widget content) => Content = content;

    /// <summary>The scrolled widget.</summary>
    public Widget? Content
    {
        get => _content;
        set
        {
            if (_content != null) RemoveChildCore(_content);
            _content = value;
            if (value != null) AddChildCore(value);
        }
    }

    /// <summary>Inner padding around the viewport.</summary>
    public Thickness Padding { get; set; } = Thickness.Zero;

    /// <summary>Whether the content can scroll vertically (default true).</summary>
    public bool VerticalScrollEnabled { get; set; } = true;

    /// <summary>Whether the content can scroll horizontally (default false).</summary>
    public bool HorizontalScrollEnabled { get; set; }

    /// <summary>Current horizontal scroll offset in pixels.</summary>
    public double ScrollX
    {
        get => _scrollX;
        set { if (_scrollX != value) { _scrollX = value; InvalidateLayout(); } }
    }

    /// <summary>Current vertical scroll offset in pixels.</summary>
    public double ScrollY
    {
        get => _scrollY;
        set { if (_scrollY != value) { _scrollY = value; InvalidateLayout(); } }
    }

    /// <summary>Maximum horizontal scroll offset (0 when content fits).</summary>
    public double MaxScrollX { get; private set; }

    /// <summary>Maximum vertical scroll offset (0 when content fits).</summary>
    public double MaxScrollY { get; private set; }

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        if (_content == null || !_content.IsVisible) return Size.Empty;
        var slot = available.Deflate(Padding);
        // Content is measured unbounded on scrollable axes.
        var cAvail = new Size(
            HorizontalScrollEnabled ? double.PositiveInfinity : slot.Width,
            VerticalScrollEnabled ? double.PositiveInfinity : slot.Height);
        _content.Measure(cAvail);
        if (double.IsPositiveInfinity(available.Width) || double.IsPositiveInfinity(available.Height))
        {
            // Unbounded context (e.g. measuring inside an auto row): use content size.
            return _content.DesiredSize.Inflate(Padding);
        }
        return available;
    }

    /// <inheritdoc />
    protected override void CoreArrange(Rect content)
    {
        var viewport = content.Deflate(Padding);
        if (_content == null || !_content.IsVisible)
        {
            _viewport = viewport;
            _showV = _showH = false;
            MaxScrollX = MaxScrollY = 0;
            return;
        }

        // Measure content against the viewport; scrollable axes are unbounded.
        var cAvail = new Size(
            HorizontalScrollEnabled ? double.PositiveInfinity : viewport.Width,
            VerticalScrollEnabled ? double.PositiveInfinity : viewport.Height);
        _content.Measure(cAvail);
        var cd = _content.DesiredSize;

        // If the content fits on an axis, offer the full viewport so star-sized content fills it.
        if (VerticalScrollEnabled && cd.Height <= viewport.Height)
        {
            _content.Measure(cAvail.WithHeight(viewport.Height));
            cd = _content.DesiredSize;
        }
        if (HorizontalScrollEnabled && cd.Width <= viewport.Width)
        {
            _content.Measure(cAvail.WithWidth(viewport.Width));
            cd = _content.DesiredSize;
        }
        MaxScrollX = HorizontalScrollEnabled ? Math.Max(0, cd.Width - viewport.Width) : 0;
        MaxScrollY = VerticalScrollEnabled ? Math.Max(0, cd.Height - viewport.Height) : 0;
        _scrollX = Math.Clamp(_scrollX, 0, MaxScrollX);
        _scrollY = Math.Clamp(_scrollY, 0, MaxScrollY);
        _showV = MaxScrollY > 0;
        _showH = MaxScrollX > 0;

        // Reserve scrollbar space from the viewport when shown.
        var contentViewport = new Rect(viewport.X, viewport.Y,
            Math.Max(0, viewport.Width - (_showV ? ScrollbarThickness + 2 : 0)),
            Math.Max(0, viewport.Height - (_showH ? ScrollbarThickness + 2 : 0)));
        _viewport = contentViewport;

        var w = Math.Max(contentViewport.Width, cd.Width);
        var h = Math.Max(contentViewport.Height, cd.Height);
        _content.Arrange(new Rect(contentViewport.X - _scrollX, contentViewport.Y - _scrollY, w, h));

        _vThumb = _showV ? ComputeVerticalThumb(viewport) : Rect.Empty;
        _hThumb = _showH ? ComputeHorizontalThumb(viewport) : Rect.Empty;
    }

    Rect ComputeVerticalThumb(Rect viewport)
    {
        var trackH = viewport.Height - 2;
        var thumbH = Math.Max(24, trackH * (viewport.Height / Math.Max(1, viewport.Height + MaxScrollY)));
        var ratio = MaxScrollY <= 0 ? 0 : _scrollY / MaxScrollY;
        var y = viewport.Y + 1 + (trackH - thumbH) * ratio;
        return new Rect(viewport.Right - ScrollbarThickness - 1, y, ScrollbarThickness, thumbH);
    }

    Rect ComputeHorizontalThumb(Rect viewport)
    {
        var trackW = viewport.Width - 2;
        var thumbW = Math.Max(24, trackW * (viewport.Width / Math.Max(1, viewport.Width + MaxScrollX)));
        var ratio = MaxScrollX <= 0 ? 0 : _scrollX / MaxScrollX;
        var x = viewport.X + 1 + (trackW - thumbW) * ratio;
        return new Rect(x, viewport.Bottom - ScrollbarThickness - 1, thumbW, ScrollbarThickness);
    }

    /// <inheritdoc />
    public override Widget? HitTest(Point p)
    {
        if (!IsVisible || !IsEnabled || !Frame.Contains(p)) return null;
        if (_vThumb.Contains(p) || _hThumb.Contains(p)) return this;
        if (!_viewport.Contains(p)) return null;
        return _content?.HitTest(p) ?? this;
    }

    /// <inheritdoc />
    protected internal override void OnWheel(WheelEventArgs e)
    {
        if (VerticalScrollEnabled && MaxScrollY > 0)
        {
            ScrollY += e.DeltaY * WheelStep;
            e.Handled = true;
        }
        else if (HorizontalScrollEnabled && MaxScrollX > 0)
        {
            ScrollX += (e.DeltaY != 0 ? e.DeltaY : e.DeltaX) * WheelStep;
            e.Handled = true;
        }
        base.OnWheel(e);
    }

    /// <inheritdoc />
    protected internal override void OnMouseDown(MouseEvent e)
    {
        if (_vThumb.Contains(e.Position))
        {
            _draggingV = true;
            _dragStartPos = e.Position.Y;
            _dragStartScroll = _scrollY;
            e.Handled = true;
        }
        else if (_hThumb.Contains(e.Position))
        {
            _draggingH = true;
            _dragStartPos = e.Position.X;
            _dragStartScroll = _scrollX;
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected internal override void OnMouseMove(MouseEvent e)
    {
        if (_draggingV)
        {
            var trackH = _viewport.Height - 2;
            var thumbH = Math.Max(24, _vThumb.Height);
            var scrollable = Math.Max(0, trackH - thumbH);
            if (scrollable > 0)
                ScrollY = Math.Clamp(_dragStartScroll + (e.Position.Y - _dragStartPos) * (MaxScrollY / scrollable), 0, MaxScrollY);
            e.Handled = true;
        }
        else if (_draggingH)
        {
            var trackW = _viewport.Width - 2;
            var thumbW = Math.Max(24, _hThumb.Width);
            var scrollable = Math.Max(0, trackW - thumbW);
            if (scrollable > 0)
                ScrollX = Math.Clamp(_dragStartScroll + (e.Position.X - _dragStartPos) * (MaxScrollX / scrollable), 0, MaxScrollX);
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected internal override void OnMouseUp(MouseEvent e)
    {
        _draggingV = _draggingH = false;
    }

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        canvas.PushClip(_viewport);
        RenderChildren(canvas, theme);
        canvas.PopClip();

        if (_showV)
        {
            var track = new Rect(_viewport.Right + 1, _viewport.Y, ScrollbarThickness, _viewport.Height);
            canvas.FillRoundedRect(track, 4, theme.SurfaceActive);
            canvas.FillRoundedRect(_vThumb, 4, theme.Border);
        }
        if (_showH)
        {
            var track = new Rect(_viewport.X, _viewport.Bottom + 1, _viewport.Width, ScrollbarThickness);
            canvas.FillRoundedRect(track, 4, theme.SurfaceActive);
            canvas.FillRoundedRect(_hThumb, 4, theme.Border);
        }
    }
}
