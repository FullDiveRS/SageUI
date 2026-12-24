namespace SageUI;

/// <summary>A slider for picking a numeric value in a range, horizontal or vertical.</summary>
public class Slider : Widget
{
    double _min, _max = 100, _value;
    bool _isDragging;

    /// <summary>Creates a slider from 0 to 100, value 0.</summary>
    public Slider() => Focusable = true;

    /// <summary>Minimum value.</summary>
    public double Min
    {
        get => _min;
        set { _min = value; InvalidateLayout(); }
    }

    /// <summary>Maximum value.</summary>
    public double Max
    {
        get => _max;
        set { _max = Math.Max(value, _min); InvalidateLayout(); }
    }

    /// <summary>Current value (clamped to the range).</summary>
    public double Value
    {
        get => _value;
        set
        {
            var v = Math.Clamp(value, _min, _max);
            if (_value != v)
            {
                _value = v;
                InvalidateRender();
                ValueChanged?.Invoke(this, v);
            }
        }
    }

    /// <summary>Rounding step; 0 keeps the raw value.</summary>
    public double Step { get; set; }

    /// <summary>Orientation of the slider.</summary>
    public Orientation Orientation { get; set; } = Orientation.Horizontal;

    /// <summary>Raised when the value changes (during dragging and keyboard use).</summary>
    public event Action<Slider, double>? ValueChanged;

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available) =>
        Orientation == Orientation.Horizontal ? new Size(160, 26) : new Size(26, 160);

    double ToSliderFraction(double v) =>
        _max <= _min ? 0 : (v - _min) / (_max - _min);

    double ValueFromPosition(Point p)
    {
        var f = ContentFrame;
        double fraction;
        if (Orientation == Orientation.Horizontal)
            fraction = f.Width <= 0 ? 0 : (p.X - f.X) / f.Width;
        else
            fraction = f.Height <= 0 ? 1 : 1 - (p.Y - f.Y) / f.Height;
        var v = _min + Math.Clamp(fraction, 0, 1) * (_max - _min);
        if (Step > 0) v = Math.Round(v / Step) * Step;
        return v;
    }

    /// <inheritdoc />
    protected internal override void OnMouseDown(MouseEvent e)
    {
        _isDragging = true;
        Value = ValueFromPosition(e.Position);
        e.Handled = true;
    }

    /// <inheritdoc />
    protected internal override void OnMouseMove(MouseEvent e)
    {
        if (_isDragging)
        {
            Value = ValueFromPosition(e.Position);
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected internal override void OnMouseUp(MouseEvent e)
    {
        _isDragging = false;
        e.Handled = true;
    }

    /// <inheritdoc />
    protected internal override void OnKeyDown(KeyEvent e)
    {
        var step = Step > 0 ? Step : (_max - _min) / 20;
        var handled = true;
        switch (e.Key)
        {
            case Key.Left when Orientation == Orientation.Horizontal:
            case Key.Down when Orientation == Orientation.Vertical:
                Value -= step;
                break;
            case Key.Right when Orientation == Orientation.Horizontal:
            case Key.Up when Orientation == Orientation.Vertical:
                Value += step;
                break;
            case Key.Home:
                Value = _min;
                break;
            case Key.End:
                Value = _max;
                break;
            default:
                handled = false;
                break;
        }
        if (handled) e.Handled = true;
        base.OnKeyDown(e);
    }

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        var f = ContentFrame;
        var fraction = ToSliderFraction(_value);
        Color track = !IsEnabled ? theme.Surface.Darken(0.3) : theme.SurfaceActive;
        Color fill = !IsEnabled ? theme.Accent.Darken(0.4) : theme.Accent;

        if (Orientation == Orientation.Horizontal)
        {
            var y = f.Center.Y;
            var trackRect = new Rect(f.X, y - 2, f.Width, 4);
            canvas.FillRoundedRect(trackRect, 2, track);
            canvas.FillRoundedRect(new Rect(f.X, y - 2, f.Width * fraction, 4), 2, fill);
            var cx = f.X + f.Width * fraction;
            canvas.FillRoundedRect(new Rect(cx - 7, y - 7, 14, 14), 7, IsEnabled ? theme.AccentText : theme.TextMuted);
            canvas.StrokeRoundedRect(new Rect(cx - 7, y - 7, 14, 14), 7, 1, theme.Accent);
            if (IsFocused)
                canvas.StrokeRoundedRect(trackRect.Inflate(Thickness.All(3)), 5, 1.5, theme.Accent.WithAlphaF(0.5));
        }
        else
        {
            var x = f.Center.X;
            var trackRect = new Rect(x - 2, f.Y, 4, f.Height);
            canvas.FillRoundedRect(trackRect, 2, track);
            canvas.FillRoundedRect(new Rect(x - 2, f.Y + f.Height * (1 - fraction), 4, f.Height * fraction), 2, fill);
            var cy = f.Y + f.Height * (1 - fraction);
            canvas.FillRoundedRect(new Rect(x - 7, cy - 7, 14, 14), 7, IsEnabled ? theme.AccentText : theme.TextMuted);
            canvas.StrokeRoundedRect(new Rect(x - 7, cy - 7, 14, 14), 7, 1, theme.Accent);
        }
    }
}

/// <summary>A progress bar with determinate and indeterminate (animated) modes.</summary>
public class ProgressBar : Widget
{
    double _value;

    /// <summary>Creates a progress bar.</summary>
    public ProgressBar() { }

    /// <summary>Creates a progress bar with a 0..1 value.</summary>
    public ProgressBar(double value) => _value = Math.Clamp(value, 0, 1);

    /// <summary>Progress from 0 (empty) to 1 (full); values are clamped.</summary>
    public double Value
    {
        get => _value;
        set { if (_value != Math.Clamp(value, 0, 1)) { _value = Math.Clamp(value, 0, 1); InvalidateRender(); } }
    }

    /// <summary>Animated "working…" mode without a known completion point.</summary>
    public bool IsIndeterminate { get; set; }

    /// <summary>Bar height override; default 8.</summary>
    public double BarHeight { get; set; } = 8;

    /// <summary>Bar color override; null uses the accent.</summary>
    public Color? BarColor { get; set; }

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available) => new(available.Width, BarHeight);

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        var f = ContentFrame;
        var y = f.Y + (f.Height - BarHeight) / 2;
        var track = new Rect(f.X, y, f.Width, BarHeight);
        canvas.FillRoundedRect(track, BarHeight / 2, theme.SurfaceActive);
        var fill = BarColor ?? theme.Accent;
        if (IsIndeterminate)
        {
            // Sweep a segment across the track using the app clock.
            var now = Window?.App?.NowMilliseconds ?? 0;
            var phase = (now % 1600) / 1600.0;
            var segW = Math.Max(24, f.Width * 0.25);
            var x = -segW + (f.Width + segW) * phase;
            var seg = new Rect(f.X + Math.Max(0, x), y, Math.Min(segW, f.Width), BarHeight);
            if (seg.Width > 0) canvas.FillRoundedRect(seg, BarHeight / 2, fill);
            Window?.RequestAnimationFrame();
        }
        else if (_value > 0)
        {
            var w = Math.Max(f.Width * _value, BarHeight); // pill-shaped minimum
            canvas.FillRoundedRect(new Rect(f.X, y, Math.Min(w, f.Width), BarHeight), BarHeight / 2, fill);
        }
    }
}
