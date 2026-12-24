namespace SageUI;

/// <summary>A static text label with optional wrapping, alignment and color override.</summary>
public class Label : Widget
{
    string _text = "";

    /// <summary>Creates an empty label.</summary>
    public Label() { }

    /// <summary>Creates a label with the given text.</summary>
    public Label(string text) => _text = text;

    /// <summary>The displayed text.</summary>
    public string Text
    {
        get => _text;
        set { if (_text != value) { _text = value; InvalidateLayout(); } }
    }

    /// <summary>Font size; NaN uses the theme body size.</summary>
    public double FontSize { get; set; } = double.NaN;

    /// <summary>Font weight.</summary>
    public FontWeight FontWeight { get; set; } = FontWeight.Normal;

    /// <summary>Text color; null uses the theme text color.</summary>
    public Color? TextColor { get; set; }

    /// <summary>Horizontal text alignment inside the label.</summary>
    public TextAlignment Align { get; set; } = TextAlignment.Start;

    /// <summary>Whether long text wraps onto multiple lines (default false; truncated with an ellipsis).</summary>
    public bool Wrap { get; set; }

    /// <summary>When true, renders with the theme's muted text color (unless <see cref="TextColor"/> is set).</summary>
    public bool IsMuted { get; set; }

    /// <summary>Resolved font (theme-aware).</summary>
    public Font ResolveFont(Theme theme) => new(double.IsNaN(FontSize) ? theme.BodyFontSize : FontSize, FontWeight);

    List<TextLayout.Line>? _lines;
    Rect _lastContent;

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        var metrics = UiServices.TextMetrics;
        if (metrics == null) return Size.Empty;
        var theme = Window?.Theme ?? UiServices.App?.Theme ?? new Theme();
        var font = ResolveFont(theme);
        if (Wrap)
        {
            var maxW = double.IsPositiveInfinity(available.Width) ? double.PositiveInfinity : available.Width;
            _lines = TextLayout.Wrap(_text, font, maxW, metrics);
            var w = _lines.Count == 0 ? 0 : _lines.Max(l => l.Width);
            var lh = metrics.MeasureLineHeight(font);
            return new Size(w, lh * Math.Max(1, _lines.Count));
        }
        _lines = null;
        var size = metrics.Measure(_text, font, multiline: false);
        return size;
    }

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        var content = ContentFrame;
        var font = ResolveFont(theme);
        var color = TextColor ?? (IsMuted ? theme.TextMuted : theme.Text);

        if (Wrap)
        {
            // Re-wrap at the actual arranged width (may differ from measure context).
            var metrics = UiServices.TextMetrics;
            if (metrics == null)
            {
                canvas.DrawText(_text, content, font, color, Align, ellipsize: true, multiline: false);
                RenderChildren(canvas, theme);
                return;
            }
            if (_lines == null || _lastContent.Width != content.Width)
            {
                _lines = TextLayout.Wrap(_text, font, content.Width, metrics);
                _lastContent = content;
            }
            var lh = metrics.MeasureLineHeight(font);
            var y = content.Y;
            foreach (var line in _lines)
            {
                var lineRect = new Rect(content.X, y, content.Width, lh);
                canvas.DrawText(_text.Substring(line.Start, line.Length), lineRect, font, color, Align, ellipsize: false, multiline: false);
                y += lh;
            }
        }
        else
        {
            canvas.DrawText(_text, content, font, color, Align, ellipsize: true, multiline: false);
        }
        RenderChildren(canvas, theme);
    }
}

/// <summary>Label factories with theme-driven presets.</summary>
public static partial class Ui
{
    /// <summary>Large bold heading.</summary>
    public static Label H1(string text) => new(text) { FontSize = double.NaN, FontWeight = FontWeight.Bold };

    /// <summary>Sub-heading in semi-bold.</summary>
    public static Label H2(string text) => new(text) { FontWeight = FontWeight.SemiBold };

    /// <summary>Muted secondary text.</summary>
    public static Label Muted(string text) => new(text) { IsMuted = true };

    /// <summary>Body text label (plain).</summary>
    public static Label Text(string text) => new(text);
}
