namespace SageUI;

/// <summary>A push button with normal, primary (accent) and danger visual styles.</summary>
public class Button : Widget
{
    string _text = "";

    /// <summary>Creates an empty button.</summary>
    public Button() => Focusable = true;

    /// <summary>Creates a button with a caption.</summary>
    public Button(string text) : this() => _text = text;

    /// <summary>Button caption.</summary>
    public string Text
    {
        get => _text;
        set { if (_text != value) { _text = value; InvalidateLayout(); } }
    }

    /// <summary>Primary style: filled with the accent color.</summary>
    public bool IsPrimary { get; set; }

    /// <summary>Danger style: filled with the danger color.</summary>
    public bool IsDanger { get; set; }

    /// <summary>Extra horizontal padding inside the button (beyond the theme default).</summary>
    public double PaddingExtra { get; set; }

    /// <summary>Font size override; NaN uses theme body size.</summary>
    public double FontSize { get; set; } = double.NaN;

    /// <summary>Corner radius override; -1 uses the theme default.</summary>
    public double CornerRadius { get; set; } = -1;

    /// <summary>Raised when the button is clicked (same as <see cref="Widget.Clicked"/>).</summary>
    public event Action<Button>? Click
    {
        add => Clicked += v => value((Button)v);
        remove => Clicked -= v => value((Button)v);
    }

    /// <summary>Programmatically invokes the click (fires events, not the protected virtual).</summary>
    public void InvokeClick() => RaiseClick();

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        var metrics = UiServices.TextMetrics;
        if (metrics == null) return new Size(0, 0);
        var theme = Window?.Theme ?? UiServices.App?.Theme ?? new Theme();
        var font = new Font(double.IsNaN(FontSize) ? theme.BodyFontSize : FontSize, FontWeight.Medium);
        var ts = metrics.Measure(_text, font);
        var h = Math.Max(theme.ControlHeight, ts.Height + 12);
        var w = Math.Max(64, ts.Width + theme.ControlPadding * 2 + PaddingExtra * 2);
        return new Size(w, h);
    }

    /// <inheritdoc />
    protected internal override void OnClick()
    {
        // default action none; Clicked event carries the intent.
    }

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        var f = ContentFrame;
        var radius = CornerRadius < 0 ? theme.CornerRadius : CornerRadius;
        var metrics = UiServices.TextMetrics!;
        var font = new Font(double.IsNaN(FontSize) ? theme.BodyFontSize : FontSize, FontWeight.Medium);

        Color fill, border, text;
        if (IsPrimary || IsDanger)
        {
            var baseColor = IsDanger ? theme.Danger : theme.Accent;
            fill = !IsEnabled ? baseColor.Darken(0.45)
                 : _isPressed ? baseColor.Darken(0.15)
                 : _isHovered ? baseColor.Lighten(0.08)
                 : baseColor;
            border = fill;
            text = theme.AccentText;
        }
        else
        {
            fill = !IsEnabled ? theme.Surface.Darken(0.35)
                 : _isPressed ? theme.SurfaceActive
                 : _isHovered ? theme.SurfaceHover
                 : theme.Surface;
            border = theme.Border;
            text = theme.Text;
        }

        canvas.FillRoundedRect(f, radius, fill);
        canvas.StrokeRoundedRect(f.Deflate(Thickness.All(0.5)), radius, 1, border);

        var labelRect = new Rect(f.X + 8, f.Y, f.Width - 16, f.Height);
        canvas.DrawText(_text, labelRect, font, text, TextAlignment.Center, ellipsize: true);
    }
}

/// <summary>A check box with a label; toggles by click or the Space key when focused.</summary>
public class CheckBox : Widget
{
    string _text = "";
    bool _isChecked;

    /// <summary>Creates an unchecked check box.</summary>
    public CheckBox() => Focusable = true;

    /// <summary>Creates a check box with a caption.</summary>
    public CheckBox(string text) : this() => _text = text;

    /// <summary>Creates a check box with a caption and initial state.</summary>
    public CheckBox(string text, bool isChecked) : this(text) => _isChecked = isChecked;

    /// <summary>Caption text.</summary>
    public string Text
    {
        get => _text;
        set { if (_text != value) { _text = value; InvalidateLayout(); } }
    }

    /// <summary>Checked state.</summary>
    public bool IsChecked
    {
        get => _isChecked;
        set { if (_isChecked != value) { _isChecked = value; InvalidateRender(); CheckedChanged?.Invoke(this, _isChecked); } }
    }

    /// <summary>Raised when the checked state changes.</summary>
    public event Action<CheckBox, bool>? CheckedChanged;

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        var metrics = UiServices.TextMetrics;
        if (metrics == null) return Size.Empty;
        var theme = Window?.Theme ?? UiServices.App?.Theme ?? new Theme();
        var ts = metrics.Measure(_text, theme.BodyFont);
        var h = Math.Max(24, ts.Height + 8);
        var w = 18 + 8 + ts.Width + 8; // box + gap + text + right pad (mirrors Render)
        return new Size(w, h);
    }

    /// <inheritdoc />
    protected internal override void OnClick()
    {
        IsChecked = !IsChecked;
    }

    /// <inheritdoc />
    protected internal override void OnKeyDown(KeyEvent e)
    {
        if (e.Key == Key.Space || e.Key == Key.Enter)
        {
            IsChecked = !IsChecked;
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        var f = ContentFrame;
        var box = 18;
        var boxRect = new Rect(f.X, f.Y + (f.Height - box) / 2, box, box);
        var radius = Math.Min(4, theme.CornerRadius);

        var fill = _isChecked ? theme.Accent : theme.Surface;
        if (!IsEnabled) fill = fill.Darken(0.4);
        else if (_isPressed) fill = _isChecked ? theme.Accent.Darken(0.15) : theme.SurfaceActive;
        else if (_isHovered && !_isChecked) fill = theme.SurfaceHover;

        canvas.FillRoundedRect(boxRect, radius, fill);
        canvas.StrokeRoundedRect(boxRect.Deflate(Thickness.All(0.5)), radius, 1,
            _isChecked ? theme.Accent : theme.Border);

        if (_isChecked)
        {
            // Draw a check mark from two line segments.
            var cx = boxRect.X + box / 2;
            var cy = boxRect.Y + box / 2;
            canvas.DrawLine(new Point(cx - 4.5, cy + 0.5), new Point(cx - 1.5, cy + 3.5), 2, theme.AccentText);
            canvas.DrawLine(new Point(cx - 1.5, cy + 3.5), new Point(cx + 4.5, cy - 3), 2, theme.AccentText);
        }

        if (IsFocused)
        {
            canvas.StrokeRoundedRect(boxRect.Inflate(Thickness.All(2)), radius + 2, 1.5, theme.Accent.WithAlphaF(0.6));
        }

        var metrics = UiServices.TextMetrics!;
        var ts = metrics.Measure(_text, theme.BodyFont);
        var textRect = new Rect(boxRect.Right + 8, f.Y, Math.Max(0, f.Width - (boxRect.Right + 8 - f.X) - 8), f.Height);
        if (_text.Length > 0)
            canvas.DrawText(_text, textRect, theme.BodyFont, IsEnabled ? theme.Text : theme.TextMuted, TextAlignment.Start, ellipsize: true);
    }
}

/// <summary>A toggle switch with a pill track and sliding knob.</summary>
public class Switch : Widget
{
    bool _isChecked;

    /// <summary>Creates a switch; also set <see cref="Widget.Width"/>/Height for layout (default 40×22).</summary>
    public Switch() => Focusable = true;

    /// <summary>Checked state.</summary>
    public bool IsChecked
    {
        get => _isChecked;
        set { if (_isChecked != value) { _isChecked = value; InvalidateRender(); CheckedChanged?.Invoke(this, _isChecked); } }
    }

    /// <summary>Raised when the checked state changes.</summary>
    public event Action<Switch, bool>? CheckedChanged;

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available) => new(40, 22);

    /// <inheritdoc />
    protected internal override void OnClick() => IsChecked = !IsChecked;

    /// <inheritdoc />
    protected internal override void OnKeyDown(KeyEvent e)
    {
        if (e.Key == Key.Space || e.Key == Key.Enter)
        {
            IsChecked = !IsChecked;
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        var f = ContentFrame;
        var radius = f.Height / 2;
        var fill = !IsEnabled ? theme.Surface.Darken(0.4)
                 : _isChecked ? theme.Accent
                 : _isHovered ? theme.SurfaceHover : theme.Surface;
        canvas.FillRoundedRect(f, radius, fill);
        canvas.StrokeRoundedRect(f.Deflate(Thickness.All(0.5)), radius, 1, _isChecked ? theme.Accent : theme.Border);

        var knob = _isChecked ? f.Right - f.Height + 2 : f.X + 2;
        canvas.FillRoundedRect(new Rect(knob, f.Y + 2, f.Height - 4, f.Height - 4), radius - 2, theme.AccentText);
    }
}
