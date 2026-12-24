namespace SageUI;

/// <summary>
/// A single-line editable text field with selection, clipboard support, placeholder text,
/// password masking and a blinking caret.
/// </summary>
public class TextBox : Widget
{
    string _text = "";
    int _caret;
    int _selectionAnchor = -1;      // -1 = no selection
    double _scrollX;
    bool _isDraggingSelection;

    /// <summary>Creates an empty text box.</summary>
    public TextBox() => Focusable = true;

    /// <summary>Creates a text box with initial text.</summary>
    public TextBox(string text) : this() => _text = text.Replace("\n", " ").Replace("\r", " ");

    /// <summary>The text content. Newlines are replaced with spaces (single-line control).</summary>
    public string Text
    {
        get => _text;
        set
        {
            value = value.Replace("\n", " ").Replace("\r", " ");
            if (_text != value)
            {
                _text = value;
                _caret = Math.Min(_caret, _text.Length);
                _selectionAnchor = -1;
                InvalidateRender();
                TextChanged?.Invoke(this, _text);
            }
        }
    }

    /// <summary>Gray hint text shown while empty and unfocused.</summary>
    public string? Placeholder { get; set; }

    /// <summary>Masks characters as bullets (for passwords).</summary>
    public bool IsPassword { get; set; }

    /// <summary>Prevents editing while still allowing selection and copying.</summary>
    public bool IsReadOnly { get; set; }

    /// <summary>Raised after the text changed.</summary>
    public event Action<TextBox, string>? TextChanged;

    /// <summary>Raised when Enter is pressed.</summary>
    public event Action<TextBox, string>? Submitted;

    /// <summary>Caret position as a character index.</summary>
    public int CaretIndex => _caret;

    /// <summary>True when a text range is selected.</summary>
    public bool HasSelection => _selectionAnchor >= 0 && _selectionAnchor != _caret;

    /// <summary>The currently selected text, or the empty string.</summary>
    public string SelectedText
    {
        get
        {
            if (!HasSelection) return "";
            var (a, b) = (Math.Min(_selectionAnchor, _caret), Math.Max(_selectionAnchor, _caret));
            return _text[a..b];
        }
    }

    /// <summary>Selects the whole text.</summary>
    public void SelectAll()
    {
        _selectionAnchor = 0;
        _caret = _text.Length;
        InvalidateRender();
    }

    /// <summary>Clears the selection.</summary>
    public void ClearSelection()
    {
        _selectionAnchor = -1;
        InvalidateRender();
    }

    (int Start, int End) SelectionRange => (Math.Min(_selectionAnchor, _caret), Math.Max(_selectionAnchor, _caret));

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        var metrics = UiServices.TextMetrics;
        var theme = Window?.Theme ?? UiServices.App?.Theme ?? new Theme();
        var h = Math.Max(theme.ControlHeight, metrics == null ? theme.ControlHeight : metrics.MeasureLineHeight(theme.BodyFont) + 10);
        if (double.IsPositiveInfinity(available.Width)) return new Size(120, h);
        return new Size(Math.Max(60, available.Width), h);
    }

    double HorizontalPadding => 10;

    string DisplayText => IsPassword ? new string('•', _text.Length) : _text;

    double CaretX(Theme theme, ITextMetrics metrics)
    {
        var font = theme.BodyFont;
        var shown = IsPassword ? new string('•', _caret) : _text[.._caret];
        return metrics.MeasureWidth(shown, font);
    }

    /// <inheritdoc />
    protected internal override void OnTextInput(TextInputEventArgs e)
    {
        if (IsReadOnly || e.Handled) return;
        var insert = e.Text.Replace("\n", "").Replace("\r", "");
        if (insert.Length == 0) return;
        if (HasSelection) DeleteSelection();
        _text = _text[.._caret] + insert + _text[_caret..];
        _caret += insert.Length;
        _scrollX = double.NaN; // force re-scroll
        InvalidateRender();
        TextChanged?.Invoke(this, _text);
        e.Handled = true;
    }

    void DeleteSelection()
    {
        var (a, b) = SelectionRange;
        _text = _text[..a] + _text[b..];
        _caret = a;
        _selectionAnchor = -1;
    }

    void MoveWord(out int wordStart, out int wordEnd)
    {
        wordStart = _caret; wordEnd = _caret;
        while (wordStart > 0 && !char.IsWhiteSpace(_text[wordStart - 1])) wordStart--;
        while (wordEnd < _text.Length && !char.IsWhiteSpace(_text[wordEnd])) wordEnd++;
    }

    /// <inheritdoc />
    protected internal override void OnKeyDown(KeyEvent e)
    {
        if (e.Handled) return;
        var metrics = UiServices.TextMetrics;
        var clip = Window?.App?.Clipboard;
        var changed = false;

        switch (e.Key)
        {
            case Key.Left:
                if (e.HasShift && _selectionAnchor < 0) _selectionAnchor = _caret;
                _caret = Math.Max(0, e.HasControl ? MoveWordStart() : _caret - 1);
                if (!e.HasShift) _selectionAnchor = -1;
                break;
            case Key.Right:
                if (e.HasShift && _selectionAnchor < 0) _selectionAnchor = _caret;
                _caret = Math.Min(_text.Length, e.HasControl ? MoveWordEnd() : _caret + 1);
                if (!e.HasShift) _selectionAnchor = -1;
                break;
            case Key.Home:
                if (e.HasShift && _selectionAnchor < 0) _selectionAnchor = _caret;
                _caret = 0;
                if (!e.HasShift) _selectionAnchor = -1;
                break;
            case Key.End:
                if (e.HasShift && _selectionAnchor < 0) _selectionAnchor = _caret;
                _caret = _text.Length;
                if (!e.HasShift) _selectionAnchor = -1;
                break;
            case Key.Backspace:
                if (IsReadOnly) break;
                if (HasSelection) { DeleteSelection(); changed = true; }
                else if (_caret > 0)
                {
                    _text = _text[..(_caret - 1)] + _text[_caret..];
                    _caret--;
                    changed = true;
                }
                break;
            case Key.Delete:
                if (IsReadOnly) break;
                if (HasSelection) { DeleteSelection(); changed = true; }
                else if (_caret < _text.Length)
                {
                    _text = _text[.._caret] + _text[(_caret + 1)..];
                    changed = true;
                }
                break;
            case Key.Enter:
                Submitted?.Invoke(this, _text);
                e.Handled = true;
                InvalidateRender();
                return;
            case Key.A when e.HasControl:
                SelectAll();
                e.Handled = true;
                InvalidateRender();
                return;
            case Key.C when e.HasControl:
                if (clip != null && HasSelection) clip.SetText(SelectedText);
                e.Handled = true;
                return;
            case Key.X when e.HasControl:
                if (!IsReadOnly && clip != null && HasSelection)
                {
                    clip.SetText(SelectedText);
                    DeleteSelection();
                    changed = true;
                }
                e.Handled = true;
                break;
            case Key.V when e.HasControl:
                if (!IsReadOnly && clip != null && clip.GetText() is { } pasted)
                {
                    if (HasSelection) DeleteSelection();
                    pasted = pasted.Replace("\n", " ").Replace("\r", " ");
                    _text = _text[.._caret] + pasted + _text[_caret..];
                    _caret += pasted.Length;
                    changed = true;
                }
                e.Handled = true;
                break;
            case Key.Escape:
                ClearSelection();
                e.Handled = true;
                return;
            default:
                return;
        }

        _caret = Math.Clamp(_caret, 0, _text.Length);
        if (changed)
        {
            _scrollX = double.NaN;
            TextChanged?.Invoke(this, _text);
        }
        InvalidateRender();
        e.Handled = true;
    }

    int MoveWordStart()
    {
        var i = _caret;
        while (i > 0 && char.IsWhiteSpace(_text[i - 1])) i--;
        while (i > 0 && !char.IsWhiteSpace(_text[i - 1])) i--;
        return i;
    }

    int MoveWordEnd()
    {
        var i = _caret;
        while (i < _text.Length && char.IsWhiteSpace(_text[i])) i++;
        while (i < _text.Length && !char.IsWhiteSpace(_text[i])) i++;
        return i;
    }

    /// <inheritdoc />
    protected internal override void OnMouseDown(MouseEvent e)
    {
        if (UiServices.TextMetrics is not { } metrics) return;
        var theme = Window!.Theme;
        _isDraggingSelection = true;
        _caret = CaretFromPoint(e.Position, theme, metrics);
        _selectionAnchor = _caret;
        InvalidateRender();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected internal override void OnMouseMove(MouseEvent e)
    {
        if (!_isDraggingSelection || UiServices.TextMetrics is not { } metrics) return;
        var theme = Window!.Theme;
        _caret = CaretFromPoint(e.Position, theme, metrics);
        InvalidateRender();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected internal override void OnMouseUp(MouseEvent e)
    {
        _isDraggingSelection = false;
        if (_selectionAnchor == _caret) _selectionAnchor = -1;
        e.Handled = true;
    }

    int CaretFromPoint(Point p, Theme theme, ITextMetrics metrics)
    {
        var content = ContentFrame;
        var x = p.X - content.X - HorizontalPadding + _scrollX;
        // Walk the display text to find the nearest character boundary.
        var shown = DisplayText;
        for (var i = 0; i <= _text.Length; i++)
        {
            var w = metrics.MeasureWidth(shown[..Math.Min(i, shown.Length)], theme.BodyFont);
            var next = i < _text.Length ? metrics.MeasureWidth(shown[..(i + 1)], theme.BodyFont) : w;
            if (x <= (w + next) / 2)
            {
                _scrollX = Math.Clamp(_scrollX, 0, Math.Max(0, metrics.MeasureWidth(shown, theme.BodyFont) - (content.Width - HorizontalPadding * 2)));
                return i;
            }
        }
        return _text.Length;
    }

    /// <inheritdoc />
    protected internal override void OnGotFocus() => InvalidateRender();

    /// <inheritdoc />
    protected internal override void OnLostFocus()
    {
        _selectionAnchor = -1;
        InvalidateRender();
    }

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        var metrics = UiServices.TextMetrics;
        if (metrics == null) return;
        var content = ContentFrame;
        var radius = Math.Min(theme.CornerRadius, 6);
        var focused = IsFocused;

        canvas.FillRoundedRect(content, radius, theme.Surface);
        canvas.StrokeRoundedRect(content.Deflate(Thickness.All(0.5)), radius, focused ? 1.5 : 1,
            focused ? theme.Accent : theme.Border);

        var font = theme.BodyFont;
        var innerW = Math.Max(0, content.Width - HorizontalPadding * 2);
        var shown = DisplayText;

        // Keep the caret visible.
        if (double.IsNaN(_scrollX) || focused)
        {
            var caretX = CaretX(theme, metrics);
            if (focused)
            {
                if (caretX - _scrollX > innerW) _scrollX = caretX - innerW;
                if (caretX - _scrollX < 0) _scrollX = caretX;
            }
            var maxScroll = Math.Max(0, metrics.MeasureWidth(shown, font) - innerW);
            _scrollX = Math.Clamp(_scrollX, 0, maxScroll);
        }

        var textRect = new Rect(content.X + HorizontalPadding - _scrollX, content.Y, content.Width - HorizontalPadding + _scrollX, content.Height);
        canvas.PushClip(content);

        if (_text.Length == 0 && Placeholder is { } ph && !focused)
        {
            canvas.DrawText(ph, new Rect(content.X + HorizontalPadding, content.Y, innerW, content.Height),
                font, theme.TextMuted, TextAlignment.Start);
        }
        else
        {
            // Selection highlight.
            if (HasSelection)
            {
                var (a, b) = SelectionRange;
                var selShown = IsPassword ? new string('•', b) : _text[..b];
                var selStartShown = IsPassword ? new string('•', a) : _text[..a];
                var x1 = metrics.MeasureWidth(selStartShown, font);
                var x2 = metrics.MeasureWidth(selShown, font);
                canvas.FillRect(new Rect(textRect.X + x1, content.Y + 3, x2 - x1, content.Height - 6), theme.Selection);
            }

            var color = IsReadOnly ? theme.TextMuted : theme.Text;
            canvas.DrawText(shown, textRect, font, color, TextAlignment.Start, ellipsize: false);

            // Blinking caret.
            if (focused)
            {
                var now = Window?.App?.NowMilliseconds ?? 0;
                if ((now / 530) % 2 == 0)
                {
                    var cx = textRect.X + CaretX(theme, metrics);
                    canvas.FillRect(new Rect(cx, content.Y + 4, 1.5, content.Height - 8), theme.Text);
                    Window?.RequestAnimationFrame(); // keep animating the blink
                }
            }
        }

        canvas.PopClip();
    }
}

/// <summary>
/// A multi-line text editor with word wrapping, full caret navigation, selection
/// (mouse drag, Shift+arrows, Ctrl+A), clipboard integration (Ctrl+C/X/V) and auto-scroll.
/// </summary>
public class TextArea : Widget
{
    string _text = "";
    int _caret;
    int _selectionAnchor = -1;      // -1 = no selection
    double _scrollY;
    List<TextLayout.Line> _lines = [new(0, 0, 0)];
    Rect _lastContent;
    bool _linesDirty = true;
    bool _isDraggingSelection;

    /// <summary>Creates an empty text area.</summary>
    public TextArea() => Focusable = true;

    /// <summary>Creates a text area with initial text.</summary>
    public TextArea(string text) : this() => _text = text;

    /// <summary>The text content.</summary>
    public string Text
    {
        get => _text;
        set
        {
            if (_text != value)
            {
                _text = value;
                _caret = Math.Min(_caret, _text.Length);
                _selectionAnchor = -1;
                _linesDirty = true;
                InvalidateLayout();
                TextChanged?.Invoke(this, _text);
            }
        }
    }

    /// <summary>Placeholder hint shown when empty.</summary>
    public string? Placeholder { get; set; }

    /// <summary>Prevents editing (selection and copying still work).</summary>
    public bool IsReadOnly { get; set; }

    /// <summary>Raised after the text changed.</summary>
    public event Action<TextArea, string>? TextChanged;

    /// <summary>Caret position as a character index.</summary>
    public int CaretIndex => _caret;

    /// <summary>True when a text range is selected.</summary>
    public bool HasSelection => _selectionAnchor >= 0 && _selectionAnchor != _caret;

    /// <summary>The currently selected text, or the empty string.</summary>
    public string SelectedText
    {
        get
        {
            if (!HasSelection) return "";
            var (a, b) = SelectionRange;
            return _text[a..b];
        }
    }

    /// <summary>Selects the whole text and keeps the caret at the end.</summary>
    public void SelectAll()
    {
        _selectionAnchor = 0;
        _caret = _text.Length;
        _linesDirty = true;
        InvalidateRender();
    }

    /// <summary>Clears the selection (caret unchanged).</summary>
    public void ClearSelection()
    {
        _selectionAnchor = -1;
        InvalidateRender();
    }

    (int Start, int End) SelectionRange => (Math.Min(_selectionAnchor, _caret), Math.Max(_selectionAnchor, _caret));

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        var metrics = UiServices.TextMetrics;
        var theme = Window?.Theme ?? UiServices.App?.Theme ?? new Theme();
        var lh = metrics?.MeasureLineHeight(theme.BodyFont) ?? 18;
        var w = double.IsPositiveInfinity(available.Width) ? 200 : Math.Max(120, available.Width);
        return new Size(w, Math.Max(72, lh * 4 + 12));
    }

    void Relayout(Theme theme, ITextMetrics metrics, double width)
    {
        _lines = TextLayout.Wrap(_text, theme.BodyFont, width, metrics, wrap: true);
        _linesDirty = false;
    }

    (int Line, int Col) CaretLine(Theme theme, ITextMetrics metrics, double width)
    {
        if (_linesDirty) Relayout(theme, metrics, width);
        return TextLayout.PositionToLine(_lines, _caret);
    }

    void DeleteSelection()
    {
        var (a, b) = SelectionRange;
        _text = _text[..a] + _text[b..];
        _caret = a;
        _selectionAnchor = -1;
        _linesDirty = true;
    }

    void InsertAtCaret(string insert, bool multiline = false)
    {
        if (HasSelection) DeleteSelection();
        if (!multiline) insert = insert.Replace("\r", "");
        _text = _text[.._caret] + insert + _text[_caret..];
        _caret += insert.Length;
        _linesDirty = true;
        InvalidateLayout();
        TextChanged?.Invoke(this, _text);
    }

    /// <inheritdoc />
    protected internal override void OnTextInput(TextInputEventArgs e)
    {
        if (IsReadOnly || e.Handled) return;
        var insert = e.Text;
        if (insert.Length == 0) return;
        InsertAtCaret(insert, multiline: false);
        e.Handled = true;
    }

    /// <inheritdoc />
    protected internal override void OnKeyDown(KeyEvent e)
    {
        if (e.Handled) return;
        var theme = Window!.Theme;
        var metrics = UiServices.TextMetrics;
        if (metrics == null) return;
        var content = ContentFrame;
        var width = Math.Max(1, content.Width - 16);
        if (_linesDirty) Relayout(theme, metrics, width);
        var (line, col) = CaretLine(theme, metrics, width);
        var clip = Window?.App?.Clipboard;
        var changed = false;

        // Extend selection with Shift; collapse without.
        bool WithShift()
        {
            if (e.HasShift && _selectionAnchor < 0) _selectionAnchor = _caret;
            return e.HasShift;
        }

        switch (e.Key)
        {
            case Key.Left:
                WithShift();
                _caret = e.HasControl ? WordStart(_caret) : Math.Max(0, _caret - 1);
                if (!e.HasShift) _selectionAnchor = -1;
                break;
            case Key.Right:
                WithShift();
                _caret = e.HasControl ? WordEnd(_caret) : Math.Min(_text.Length, _caret + 1);
                if (!e.HasShift) _selectionAnchor = -1;
                break;
            case Key.Up:
                WithShift();
                _caret = TextLayout.LineToPosition(_lines, Math.Max(0, line - 1), col);
                if (!e.HasShift) _selectionAnchor = -1;
                break;
            case Key.Down:
                WithShift();
                _caret = TextLayout.LineToPosition(_lines, Math.Min(_lines.Count - 1, line + 1), col);
                if (!e.HasShift) _selectionAnchor = -1;
                break;
            case Key.Home:
                WithShift();
                _caret = e.HasControl ? 0 : TextLayout.LineToPosition(_lines, line, 0);
                if (!e.HasShift) _selectionAnchor = -1;
                break;
            case Key.End:
                WithShift();
                _caret = e.HasControl ? _text.Length : TextLayout.LineToPosition(_lines, line, _lines[line].Length);
                if (!e.HasShift) _selectionAnchor = -1;
                break;
            case Key.PageUp:
                WithShift();
                _caret = TextLayout.LineToPosition(_lines, Math.Max(0, line - VisibleRows(content, theme, metrics)), col);
                if (!e.HasShift) _selectionAnchor = -1;
                break;
            case Key.PageDown:
                WithShift();
                _caret = TextLayout.LineToPosition(_lines, Math.Min(_lines.Count - 1, line + VisibleRows(content, theme, metrics)), col);
                if (!e.HasShift) _selectionAnchor = -1;
                break;
            case Key.Enter:
                if (!IsReadOnly) { InsertAtCaret("\n", multiline: true); changed = true; }
                break;
            case Key.Tab:
                if (!IsReadOnly) { InsertAtCaret("    "); changed = true; }
                break;
            case Key.Backspace:
                if (!IsReadOnly)
                {
                    if (HasSelection) { DeleteSelection(); changed = true; }
                    else if (_caret > 0)
                    {
                        _text = _text[..(_caret - 1)] + _text[_caret..];
                        _caret--;
                        _linesDirty = true;
                        changed = true;
                    }
                }
                break;
            case Key.Delete:
                if (!IsReadOnly)
                {
                    if (HasSelection) { DeleteSelection(); changed = true; }
                    else if (_caret < _text.Length)
                    {
                        _text = _text[.._caret] + _text[(_caret + 1)..];
                        _linesDirty = true;
                        changed = true;
                    }
                }
                break;
            case Key.A when e.HasControl:
                SelectAll();
                e.Handled = true;
                return;
            case Key.C when e.HasControl:
                if (clip != null && HasSelection) clip.SetText(SelectedText);
                e.Handled = true;
                return;
            case Key.X when e.HasControl:
                if (!IsReadOnly && clip != null && HasSelection)
                {
                    clip.SetText(SelectedText);
                    DeleteSelection();
                    changed = true;
                }
                e.Handled = true;
                break;
            case Key.V when e.HasControl:
                if (!IsReadOnly && clip != null && clip.GetText() is { } pasted)
                {
                    InsertAtCaret(pasted, multiline: true);
                    changed = true;
                }
                e.Handled = true;
                break;
            case Key.Escape:
                ClearSelection();
                e.Handled = true;
                return;
            default:
                e.Handled = false;
                return;
        }

        _caret = Math.Clamp(_caret, 0, _text.Length);
        if (_selectionAnchor > _text.Length) _selectionAnchor = _text.Length;
        if (changed) TextChanged?.Invoke(this, _text);
        e.Handled = true;
        InvalidateRender();
    }

    int WordStart(int from)
    {
        var i = from;
        while (i > 0 && char.IsWhiteSpace(_text[i - 1])) i--;
        while (i > 0 && !char.IsWhiteSpace(_text[i - 1])) i--;
        return i;
    }

    int WordEnd(int from)
    {
        var i = from;
        while (i < _text.Length && char.IsWhiteSpace(_text[i])) i++;
        while (i < _text.Length && !char.IsWhiteSpace(_text[i])) i++;
        return i;
    }

    int VisibleRows(Rect content, Theme theme, ITextMetrics metrics)
    {
        var lh = metrics.MeasureLineHeight(theme.BodyFont);
        return Math.Max(1, (int)((content.Height - 12) / lh));
    }

    /// <inheritdoc />
    protected internal override void OnWheel(WheelEventArgs e)
    {
        var metrics = UiServices.TextMetrics;
        if (metrics == null) return;
        var theme = Window!.Theme;
        var lh = metrics.MeasureLineHeight(theme.BodyFont);
        var content = ContentFrame;
        var total = _lines.Count * lh;
        var maxScroll = Math.Max(0, total + 8 - content.Height);
        if (total > content.Height - 8)
        {
            _scrollY = Math.Clamp(_scrollY + e.DeltaY * 48, 0, maxScroll);
            e.Handled = true;
        }
        else if (_scrollY != 0)
        {
            _scrollY = 0;
            e.Handled = true;
        }
    }

    // Maps a window-space point to a caret index using the laid-out lines.
    int CaretFromPoint(Point p, Theme theme, ITextMetrics metrics)
    {
        var content = ContentFrame;
        Relayout(theme, metrics, Math.Max(1, content.Width - 16));
        var lh = metrics.MeasureLineHeight(theme.BodyFont);
        var lineIndex = Math.Clamp((int)((p.Y - content.Y - 6 + _scrollY) / lh), 0, _lines.Count - 1);
        var l = _lines[lineIndex];
        var segment = _text.Substring(l.Start, l.Length);
        var x = p.X - content.X - 8;
        var col = 0;
        for (var i = 0; i <= segment.Length; i++)
        {
            if (metrics.MeasureWidth(segment[..i], theme.BodyFont) >= x) break;
            col = i;
        }
        return l.Start + col;
    }

    /// <inheritdoc />
    protected internal override void OnMouseDown(MouseEvent e)
    {
        if (UiServices.TextMetrics is not { } metrics) return;
        var theme = Window!.Theme;
        _isDraggingSelection = true;
        _caret = CaretFromPoint(e.Position, theme, metrics);
        _selectionAnchor = _caret;
        InvalidateRender();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected internal override void OnMouseMove(MouseEvent e)
    {
        if (!_isDraggingSelection || UiServices.TextMetrics is not { } metrics) return;
        var theme = Window!.Theme;
        _caret = CaretFromPoint(e.Position, theme, metrics);
        InvalidateRender();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected internal override void OnMouseUp(MouseEvent e)
    {
        _isDraggingSelection = false;
        if (_selectionAnchor == _caret) _selectionAnchor = -1;
        e.Handled = true;
    }

    /// <inheritdoc />
    protected internal override void OnGotFocus() => InvalidateRender();

    /// <inheritdoc />
    protected internal override void OnLostFocus()
    {
        _selectionAnchor = -1;
        InvalidateRender();
    }

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        var metrics = UiServices.TextMetrics;
        if (metrics == null) return;
        var content = ContentFrame;
        var focused = IsFocused;
        var radius = Math.Min(theme.CornerRadius, 6);

        canvas.FillRoundedRect(content, radius, theme.Surface);
        canvas.StrokeRoundedRect(content.Deflate(Thickness.All(0.5)), radius, focused ? 1.5 : 1, focused ? theme.Accent : theme.Border);

        Relayout(theme, metrics, Math.Max(1, content.Width - 16));
        var lh = metrics.MeasureLineHeight(theme.BodyFont);
        var inner = new Rect(content.X + 8, content.Y + 6, Math.Max(1, content.Width - 16), content.Height - 12);

        // Keep the caret visible before drawing.
        var (caretLineIdx, caretCol) = TextLayout.PositionToLine(_lines, _caret);
        var caretY = caretLineIdx * lh;
        var maxScroll = Math.Max(0, _lines.Count * lh + 8 - content.Height);
        _scrollY = Math.Clamp(_scrollY, 0, maxScroll);
        if (caretY < _scrollY) _scrollY = caretY;
        else if (caretY + lh > _scrollY + inner.Height) _scrollY = caretY + lh - inner.Height;

        canvas.PushClip(content);
        if (_text.Length == 0 && Placeholder is { } ph && !focused)
        {
            canvas.DrawText(ph, new Rect(content.X + 8, content.Y + 6, content.Width - 16, lh), theme.BodyFont, theme.TextMuted);
        }
        else
        {
            // Selection highlight per visual line.
            if (HasSelection)
            {
                var (selStart, selEnd) = SelectionRange;
                for (var i = 0; i < _lines.Count; i++)
                {
                    var l = _lines[i];
                    var lineEnd = l.End;
                    var overlapStart = Math.Max(selStart, l.Start);
                    var overlapEnd = Math.Min(selEnd, lineEnd);
                    if (overlapEnd <= overlapStart)
                    {
                        // Empty line fully inside the selection still gets a highlight strip.
                        if (selStart <= l.Start && selEnd >= lineEnd && l.Length == 0 && l.Start >= selStart && l.Start <= selEnd)
                        {
                            var y0 = content.Y + 6 + i * lh - _scrollY;
                            if (y0 + lh > content.Y && y0 < content.Bottom)
                                canvas.FillRect(new Rect(inner.X, y0, Math.Max(2, metrics.MeasureWidth(" ", theme.BodyFont)), lh), theme.Selection);
                        }
                        continue;
                    }
                    var before = _text[l.Start..overlapStart];
                    var inside = _text[overlapStart..overlapEnd];
                    var x0 = inner.X + metrics.MeasureWidth(before, theme.BodyFont);
                    var w0 = metrics.MeasureWidth(inside, theme.BodyFont);
                    var ys = content.Y + 6 + i * lh - _scrollY;
                    if (ys + lh > content.Y && ys < content.Bottom)
                        canvas.FillRect(new Rect(x0, ys, w0, lh), theme.Selection);
                }
            }

            // Visible text lines.
            var visibleTop = Math.Max(0, (int)(_scrollY / lh));
            var visibleBottom = Math.Min(_lines.Count, (int)((_scrollY + content.Height) / lh) + 1);
            var y = content.Y + 6 - _scrollY + visibleTop * lh;
            for (var i = visibleTop; i < visibleBottom; i++)
            {
                var l = _lines[i];
                if (l.Length > 0)
                    canvas.DrawText(_text.Substring(l.Start, l.Length), new Rect(inner.X, y, inner.Width, lh), theme.BodyFont, theme.Text);
                y += lh;
            }

            // Blinking caret.
            if (focused && (Window?.App?.NowMilliseconds ?? 0) / 530 % 2 == 0)
            {
                var lineText = _text.Substring(_lines[caretLineIdx].Start, caretCol);
                var cx = inner.X + metrics.MeasureWidth(lineText, theme.BodyFont);
                var cy = content.Y + 6 + caretLineIdx * lh - _scrollY;
                if (cy >= content.Y - lh && cy <= content.Bottom)
                    canvas.FillRect(new Rect(cx, cy + 2, 1.5, lh - 4), theme.Text);
                Window?.RequestAnimationFrame();
            }
        }
        canvas.PopClip();
    }
}
