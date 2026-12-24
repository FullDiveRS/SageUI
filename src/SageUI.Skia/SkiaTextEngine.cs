using SkiaSharp;

namespace SageUI.Skia;

/// <summary>
/// Font resolution and text measurement for the Skia backend. Resolves a typeface from the
/// SAGEUI_FONT environment variable, well-known font file paths, or family names — and falls
/// back per character to any font that covers the glyph (so CJK text renders on any platform).
/// </summary>
public sealed class SkiaTextEngine : ITextMetrics
{
    SKTypeface? _primary;
    readonly Dictionary<char, SKTypeface?> _glyphFallbacks = [];

    // Candidate font files per platform, in priority order.
    static readonly string[] FontFileCandidates =
    [
        Environment.GetEnvironmentVariable("SAGEUI_FONT") ?? "",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
        "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
        "/usr/share/fonts/truetype/noto/NotoSans-Regular.ttf",
        "/usr/share/fonts/truetype/english/Roboto-Regular.ttf",
        "/usr/share/fonts/truetype/freefont/FreeSans.ttf",
        "/usr/share/fonts/truetype/wqy/wqy-microhei.ttc",
        "C:\\Windows\\Fonts\\segoeui.ttf",
        "C:\\Windows\\Fonts\\arial.ttf",
        "/System/Library/Fonts/Helvetica.ttc",
        "/System/Library/Fonts/PingFang.ttc",
    ];

    static readonly string[] BoldFileCandidates =
    [
        Environment.GetEnvironmentVariable("SAGEUI_FONT_BOLD") ?? "",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
        "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf",
        "C:\\Windows\\Fonts\\segoeuib.ttf",
        "C:\\Windows\\Fonts\\arialbd.ttf",
    ];

    static readonly string[] FamilyCandidates =
    [
        "Segoe UI", "Helvetica Neue", "Arial", "DejaVu Sans", "Noto Sans", "Liberation Sans", "Roboto", "sans-serif",
    ];

    /// <summary>The family actually resolved (diagnostics).</summary>
    public string FontFamily { get; private set; } = "";

    SKTypeface Primary => _primary ??= ResolvePrimary();

    SKTypeface ResolvePrimary()
    {
        foreach (var path in FontFileCandidates)
        {
            if (path.Length == 0 || !File.Exists(path)) continue;
            var tf = SKTypeface.FromFile(path);
            if (tf != null)
            {
                FontFamily = Path.GetFileName(path);
                return tf;
            }
        }
        foreach (var family in FamilyCandidates)
        {
            var tf = SKTypeface.FromFamilyName(family, SKFontStyle.Normal);
            if (tf != null && tf.FamilyName.Length > 0)
            {
                FontFamily = tf.FamilyName;
                return tf;
            }
        }
        var any = SKTypeface.FromFamilyName(null);
        FontFamily = any?.FamilyName ?? "(none)";
        return any!;
    }

    SKTypeface? ResolveBold()
    {
        foreach (var path in BoldFileCandidates)
        {
            if (path.Length == 0 || !File.Exists(path)) continue;
            var tf = SKTypeface.FromFile(path);
            if (tf != null) return tf;
        }
        return null;
    }

    SKTypeface TypefaceFor(FontWeight weight) => weight switch
    {
        FontWeight.Bold => ResolveBold() ?? Primary,
        FontWeight.SemiBold or FontWeight.Medium => ResolveBold() ?? Primary,
        _ => Primary,
    };

    // ── Glyph fallback (CJK etc.) ────────────────────────────────────────────

    bool HasGlyph(SKTypeface tf, char c) => tf.CountGlyphs([c]) > 0;

    /// <summary>Splits text into (text, typeface) runs, switching typefaces where glyphs are missing.</summary>
    public List<(string Text, SKTypeface Typeface)> SplitRuns(string text, Font font)
    {
        var primary = TypefaceFor(font.Weight);
        var runs = new List<(string, SKTypeface)>();
        var sb = new System.Text.StringBuilder();
        var current = primary;

        void Flush()
        {
            if (sb.Length > 0)
            {
                runs.Add((sb.ToString(), current));
                sb.Clear();
            }
        }

        foreach (var c in text)
        {
            SKTypeface tf;
            if (HasGlyph(primary, c))
            {
                tf = primary;
            }
            else
            {
                if (!_glyphFallbacks.TryGetValue(c, out var fallback))
                {
                    fallback = SKFontManager.Default.MatchCharacter(c);
                    _glyphFallbacks[c] = fallback;
                }
                tf = fallback ?? primary;
            }
            if (tf != current)
            {
                Flush();
                current = tf;
            }
            sb.Append(c);
        }
        Flush();
        return runs;
    }

    // ── Paints ───────────────────────────────────────────────────────────────

    internal SKPaint CreatePaint(Font font, Color color, double opacity, SKTypeface? typeface = null)
    {
        return new SKPaint
        {
            IsAntialias = true,
            Typeface = typeface ?? TypefaceFor(font.Weight),
            TextSize = (float)(double.IsNaN(font.Size) ? 14 : font.Size),
            Color = new SKColor(color.R, color.G, color.B, (byte)Math.Round(color.A * Math.Clamp(opacity, 0, 1))),
            HintingLevel = SKPaintHinting.Normal,
        };
    }

    // ── ITextMetrics ─────────────────────────────────────────────────────────

    /// <inheritdoc />
    public double MeasureWidth(string text, Font font)
    {
        double total = 0;
        foreach (var (run, typeface) in SplitRuns(text, font))
            total += MeasureWidth(run, font, typeface);
        return total;
    }

    internal double MeasureWidth(string text, Font font, SKTypeface? typeface)
    {
        using var paint = CreatePaint(font, Color.Black, 1, typeface);
        return paint.MeasureText(text);
    }

    /// <inheritdoc />
    public double MeasureLineHeight(Font font)
    {
        var size = double.IsNaN(font.Size) ? 14 : font.Size;
        using var paint = CreatePaint(new Font(size, font.Weight), Color.Black, 1, TypefaceFor(font.Weight));
        var fm = paint.FontMetrics;
        return Math.Max(1, fm.Descent - fm.Ascent);
    }

    internal double Ascent(Font font)
    {
        var size = double.IsNaN(font.Size) ? 14 : font.Size;
        using var paint = CreatePaint(new Font(size, font.Weight), Color.Black, 1, TypefaceFor(font.Weight));
        return paint.FontMetrics.Ascent;
    }

    /// <inheritdoc />
    public Size Measure(string text, Font font, bool multiline = false)
    {
        if (!multiline)
            return new Size(MeasureWidth(text, font), MeasureLineHeight(font));
        var segments = text.Split('\n');
        double w = 0;
        foreach (var s in segments) w = Math.Max(w, MeasureWidth(s, font));
        return new Size(w, MeasureLineHeight(font) * segments.Length);
    }

    /// <summary>Truncates text to fit the width, appending an ellipsis when needed.</summary>
    public string Ellipsize(string text, Font font, double maxWidth)
    {
        if (maxWidth <= 0) return "";
        if (MeasureWidth(text, font) <= maxWidth) return text;
        var ellipsis = "…";
        var ellW = MeasureWidth(ellipsis, font);
        var budget = Math.Max(0, maxWidth - ellW);
        var sb = new System.Text.StringBuilder();
        foreach (var (run, typeface) in SplitRuns(text, font))
        {
            foreach (var c in run)
            {
                var w = MeasureWidth(c.ToString(), font, typeface);
                if (MeasureWidth(sb.ToString() + c, font, typeface) > budget)
                    return sb.ToString() + ellipsis;
                sb.Append(c);
            }
        }
        return sb.ToString();
    }
}
