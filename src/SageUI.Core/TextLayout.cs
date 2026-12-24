namespace SageUI;

/// <summary>
/// Greedy word-wrapping used by <see cref="Label"/>, <see cref="TextBox"/> (single line) and
/// <see cref="TextArea"/>. Wrapping decisions are made here so every control lays out text
/// identically regardless of the rendering backend.
/// </summary>
public static class TextLayout
{
    /// <summary>A single laid-out line of text, expressed as a slice of the source string.</summary>
    public readonly record struct Line(int Start, int Length, double Width)
    {
        /// <summary>End index (exclusive) of the slice in the source string.</summary>
        public int End => Start + Length;
    }

    /// <summary>
    /// Splits <paramref name="text"/> into lines: hard breaks at every newline, plus greedy
    /// word wrapping when <paramref name="wrap"/> is set and lines exceed <paramref name="maxWidth"/>.
    /// </summary>
    public static List<Line> Wrap(string text, Font font, double maxWidth, ITextMetrics metrics, bool wrap = true)
    {
        var lines = new List<Line>();
        if (text.Length == 0)
        {
            lines.Add(new Line(0, 0, 0));
            return lines;
        }

        var lineHeight = metrics.MeasureLineHeight(font);
        var start = 0;
        while (start <= text.Length)
        {
            if (start == text.Length)
            {
                // Trailing newline: produce an empty final line.
                lines.Add(new Line(start, 0, 0));
                break;
            }
            var nl = text.IndexOf('\n', start);
            var hardEnd = nl < 0 ? text.Length : nl;
            if (!wrap || double.IsPositiveInfinity(maxWidth))
            {
                var segWidth = metrics.MeasureWidth(text[start..hardEnd], font);
                lines.Add(new Line(start, hardEnd - start, segWidth));
                if (nl < 0) break;
                start = nl + 1;
                continue;
            }

            // Greedy wrap of the hard segment.
            var segStart = start;
            while (segStart < hardEnd)
            {
                var fitEnd = FitSegment(text, segStart, hardEnd, font, maxWidth, metrics, lineHeight, out var lineWidth);
                lines.Add(new Line(segStart, fitEnd - segStart, lineWidth));
                if (fitEnd >= hardEnd) break;
                segStart = SkipBreakWhitespace(text, fitEnd, hardEnd);
                if (segStart >= hardEnd) { lines.Add(new Line(hardEnd, 0, 0)); break; }
            }
            if (nl < 0) break;
            start = nl + 1;
        }
        return lines;
    }

    // Finds how much of [segStart, hardEnd) fits on one line.
    static int FitSegment(string text, int segStart, int hardEnd, Font font, double maxWidth, ITextMetrics metrics, double lineHeight, out double width)
    {
        width = 0;
        // Fast path: whole segment fits.
        var whole = metrics.MeasureWidth(text[segStart..hardEnd], font);
        if (whole <= maxWidth || maxWidth <= 0)
        {
            width = whole;
            return hardEnd;
        }

        // Try to break at a space before the overflow point.
        var fit = FitByWidth(text, segStart, hardEnd, font, maxWidth, metrics);
        if (fit > segStart)
        {
            // Trim trailing spaces off the fitted line.
            var end = fit;
            while (end > segStart && text[end - 1] == ' ') end--;
            width = metrics.MeasureWidth(text[segStart..end], font);
            return end;
        }

        // Nothing fits (long word): hard-break the word at character granularity.
        var i = segStart;
        while (i < hardEnd)
        {
            var w = metrics.MeasureWidth(text[segStart..(i + 1)], font);
            if (w > maxWidth) break;
            i++;
            width = w;
        }
        return Math.Max(segStart + 1, i);
    }

    // Binary-search style scan for the largest prefix of [start, end) that fits maxWidth.
    static int FitByWidth(string text, int start, int end, Font font, double maxWidth, ITextMetrics metrics)
    {
        // Linear scan with early exit; text segments are short in practice.
        for (var len = end - start; len > 0; len--)
        {
            if (metrics.MeasureWidth(text[start..(start + len)], font) <= maxWidth)
                return start + len;
        }
        return start;
    }

    // Skips spaces and a single following newline at a wrap point.
    static int SkipBreakWhitespace(string text, int from, int end)
    {
        var i = from;
        while (i < end && text[i] == ' ') i++;
        return i;
    }

    /// <summary>Finds the line and column of a character index within laid-out lines.</summary>
    public static (int LineIndex, int Column) PositionToLine(List<Line> lines, int index)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            if (index <= lines[i].End) return (i, index - lines[i].Start);
        }
        return (lines.Count - 1, lines[^1].Length);
    }

    /// <summary>Finds the character index of a line/column within laid-out lines.</summary>
    public static int LineToPosition(List<Line> lines, int lineIndex, int column)
    {
        var li = Math.Clamp(lineIndex, 0, lines.Count - 1);
        var l = lines[li];
        return l.Start + Math.Min(column, l.Length);
    }
}
