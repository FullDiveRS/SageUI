namespace SageUI;

/// <summary>Row selection behavior of a <see cref="ListBox"/>.</summary>
public enum ListBoxSelectionMode
{
    /// <summary>One selected row at a time (default).</summary>
    Single,
    /// <summary>Many rows selected via Ctrl+click and Shift+click; Ctrl+A selects all.</summary>
    Multiple,
}

/// <summary>
/// A scrollable, **virtualized** list of items with single-line text per row. Only the visible
/// rows are measured, rendered and hit-tested, so lists with hundreds of thousands of items stay
/// smooth. Supports single or multiple selection (Ctrl/Shift+click, keyboard ranges), hover
/// highlight, keyboard navigation and item activation on double click.
/// </summary>
public class ListBox : Widget
{
    IReadOnlyList<object?> _items = [];
    readonly HashSet<int> _selected = [];
    int _selectedIndex = -1;
    int _rangeAnchor = -1;   // anchor row for Shift-extend in multi-select mode
    int _offset;           // first visible row
    long _lastClickTime;
    int _lastClickIndex = -1;
    int _widthSampleLimit = 200;

    /// <summary>Creates an empty list box.</summary>
    public ListBox() => Focusable = true;

    /// <summary>Creates a list box from an item collection.</summary>
    public ListBox(IReadOnlyList<object?> items) : this()
    {
        _items = items;
        if (items is System.Collections.Specialized.INotifyCollectionChanged incc)
            incc.CollectionChanged += (_, __) => OnItemsChanged();
    }

    /// <summary>Item source. Collections implementing <c>INotifyCollectionChanged</c> (e.g. <see cref="ObservableCollection{T}"/>) auto-refresh the list.</summary>
    public IReadOnlyList<object?> Items
    {
        get => _items;
        set
        {
            if (_items is System.Collections.Specialized.INotifyCollectionChanged old)
                old.CollectionChanged -= ItemsChangedHandler;
            _items = value ?? [];
            if (_items is System.Collections.Specialized.INotifyCollectionChanged @new)
                @new.CollectionChanged += ItemsChangedHandler;
            OnItemsChanged();
        }
    }

    void ItemsChangedHandler(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) => OnItemsChanged();

    void OnItemsChanged()
    {
        _selected.RemoveWhere(i => i < 0 || i >= _items.Count);
        if (_selected.Count == 0) _selectedIndex = -1;
        else
        {
            _selected.RemoveWhere(i => i >= _items.Count);
            if (!_selected.Contains(_selectedIndex))
                _selectedIndex = _selected.First();
        }
        _offset = Math.Clamp(_offset, 0, Math.Max(0, _items.Count - 1));
        InvalidateLayout();
        ItemsChanged?.Invoke(this);
    }

    /// <summary>Raised when the items collection changed (count or order).</summary>
    public event Action<ListBox>? ItemsChanged;

    /// <summary>Formats an item into its row text; the default uses <c>ToString()</c>.</summary>
    public Func<object?, string>? DisplayText { get; set; }

    /// <summary>Row selection mode (default single).</summary>
    public ListBoxSelectionMode SelectionMode { get; set; } = ListBoxSelectionMode.Single;

    /// <summary>
    /// How many items are sampled for auto-width during measure. Virtualization keeps layout
    /// O(visible); increasing this widens rows to fit deeper into the list (default 200).
    /// </summary>
    public int WidthSampleLimit
    {
        get => _widthSampleLimit;
        set { if (_widthSampleLimit != value) { _widthSampleLimit = Math.Max(10, value); InvalidateLayout(); } }
    }

    /// <summary>Index of the primary selected row (the anchor), or -1.</summary>
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            var v = Math.Clamp(value, -1, _items.Count - 1);
            if (_selectedIndex != v || (_selected.Count > 1))
            {
                _selected.Clear();
                if (v >= 0) _selected.Add(v);
                _selectedIndex = v;
                _rangeAnchor = v;
                EnsureVisible(v);
                InvalidateRender();
                SelectionChanged?.Invoke(this, v);
                SelectedIndicesChanged?.Invoke(this);
            }
        }
    }

    /// <summary>The primary selected item, or null.</summary>
    public object? SelectedItem => _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : null;

    /// <summary>All selected row indices, sorted ascending (single index in single mode).</summary>
    public IReadOnlyList<int> SelectedIndices => [.. _selected.Order()];

    /// <summary>All selected items, sorted by index ascending.</summary>
    public IReadOnlyList<object?> SelectedItems => [.. _selected.Order().Select(i => _items[i])];

    /// <summary>Selects the given indices (replaces the selection; empty clears it).</summary>
    public void SetSelectedIndices(IEnumerable<int> indices)
    {
        _selected.Clear();
        foreach (var i in indices)
            if (i >= 0 && i < _items.Count) _selected.Add(i);
        _selectedIndex = _selected.Order().LastOrDefault(-1);
        _rangeAnchor = _selected.Count > 0 ? _selected.Min() : -1; // Shift-adjusts from the top
        InvalidateRender();
        SelectionChanged?.Invoke(this, _selectedIndex);
        SelectedIndicesChanged?.Invoke(this);
    }

    /// <summary>Row height override; -1 uses the theme.</summary>
    public double RowHeight { get; set; } = -1;

    /// <summary>Raised when the primary selection changes (compatibility; also fires in multi-select).</summary>
    public event Action<ListBox, int>? SelectionChanged;

    /// <summary>Raised whenever the selection set changes (single or multi).</summary>
    public event Action<ListBox>? SelectedIndicesChanged;

    /// <summary>Raised when a row is activated by double click (or Enter).</summary>
    public event Action<ListBox, int>? ItemActivated;

    double EffectiveRowHeight(Theme theme) => RowHeight < 0 ? theme.RowHeight : RowHeight;

    string TextOf(object? item) => DisplayText != null ? DisplayText(item) : item?.ToString() ?? "";

    bool IsSelected(int index) => _selected.Contains(index);

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        var theme = Window?.Theme ?? UiServices.App?.Theme ?? new Theme();
        var rh = EffectiveRowHeight(theme);
        var metrics = UiServices.TextMetrics;
        var w = 80.0;
        if (metrics != null)
        {
            // Virtualized width: sample a bounded prefix of the list, never walk it all.
            var sample = Math.Min(_items.Count, _widthSampleLimit);
            for (var i = 0; i < sample; i++)
                w = Math.Max(w, metrics.MeasureWidth(TextOf(_items[i]), theme.BodyFont) + 20);
        }
        var h = _items.Count * rh + 8;
        var desired = new Size(w, h);
        if (double.IsPositiveInfinity(available.Width) && double.IsPositiveInfinity(available.Height)) return desired;
        return new Size(
            double.IsPositiveInfinity(available.Width) ? desired.Width : Math.Max(desired.Width, available.Width),
            double.IsPositiveInfinity(available.Height) ? desired.Height : Math.Max(Math.Min(desired.Height, available.Height), rh));
    }

    void EnsureVisible(int index)
    {
        var theme = Window!.Theme;
        var rh = EffectiveRowHeight(theme);
        var content = ContentFrame;
        var rowsVisible = Math.Max(1, (int)((content.Height - 8) / rh));
        if (index < _offset) _offset = index;
        else if (index >= _offset + rowsVisible) _offset = index - rowsVisible + 1;
        _offset = Math.Max(0, Math.Min(_offset, Math.Max(0, _items.Count - rowsVisible)));
        InvalidateRender();
    }

    int RowAt(Point p)
    {
        var theme = Window!.Theme;
        var rh = EffectiveRowHeight(theme);
        var content = ContentFrame;
        var row = (int)((p.Y - content.Y - 4) / rh);
        var rowsVisible = Math.Max(1, (int)((content.Height - 8) / rh));
        row += _offset;
        return row >= 0 && row < _items.Count && row < _offset + rowsVisible ? row : -1;
    }

    void Select(int index, bool additive, bool rangeExtend)
    {
        index = Math.Clamp(index, 0, _items.Count - 1);
        if (SelectionMode == ListBoxSelectionMode.Single)
        {
            SelectedIndex = index;
            return;
        }
        if (rangeExtend)
        {
            // Extend the range from the anchor row (last clicked / top of a programmatic selection).
            var anchor = _rangeAnchor >= 0 ? _rangeAnchor : (_selectedIndex < 0 ? index : _selectedIndex);
            _selected.Clear();
            for (var i = Math.Min(anchor, index); i <= Math.Max(anchor, index); i++)
                _selected.Add(i);
        }
        else if (additive)
        {
            if (!_selected.Remove(index)) _selected.Add(index);
            _selectedIndex = _selected.Count > 0 ? index : -1;
            _rangeAnchor = _selectedIndex;
        }
        else
        {
            _selected.Clear();
            _selected.Add(index);
            _selectedIndex = index;
            _rangeAnchor = index;
        }
        EnsureVisible(index);
        InvalidateRender();
        SelectionChanged?.Invoke(this, _selectedIndex);
        SelectedIndicesChanged?.Invoke(this);
    }

    /// <inheritdoc />
    protected internal override void OnMouseDown(MouseEvent e)
    {
        var row = RowAt(e.Position);
        if (row >= 0)
        {
            var now = Window?.App?.NowMilliseconds ?? 0;
            var isDouble = row == _lastClickIndex && now - _lastClickTime < 400;
            var additive = e.Modifiers.HasFlag(KeyModifiers.Control);
            var rangeExtend = e.Modifiers.HasFlag(KeyModifiers.Shift);
            _lastClickTime = now;
            _lastClickIndex = row;
            Select(row, additive, rangeExtend);
            if (isDouble && !additive && !rangeExtend) ItemActivated?.Invoke(this, row);
        }
        else if (SelectionMode == ListBoxSelectionMode.Multiple && !e.Modifiers.HasFlag(KeyModifiers.Control))
        {
            ClearSelection();
        }
        e.Handled = true;
    }

    /// <summary>Clears the selection.</summary>
    public void ClearSelection() => SetSelectedIndices([]);

    /// <inheritdoc />
    protected internal override void OnWheel(WheelEventArgs e)
    {
        var theme = Window!.Theme;
        var rh = EffectiveRowHeight(theme);
        var content = ContentFrame;
        var rowsVisible = Math.Max(1, (int)((content.Height - 8) / rh));
        _offset = Math.Clamp(_offset + (int)(e.DeltaY * 2), 0, Math.Max(0, _items.Count - rowsVisible));
        InvalidateRender();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected internal override void OnKeyDown(KeyEvent e)
    {
        if (_items.Count == 0) return;
        var theme = Window!.Theme;
        var content = ContentFrame;
        var rh = EffectiveRowHeight(theme);
        var rowsVisible = Math.Max(1, (int)((content.Height - 8) / rh));
        var multi = SelectionMode == ListBoxSelectionMode.Multiple;

        switch (e.Key)
        {
            case Key.Up:
            case Key.Down:
            case Key.Home:
            case Key.End:
            case Key.PageUp:
            case Key.PageDown:
            {
                var target = e.Key switch
                {
                    Key.Up => _selectedIndex < 0 ? 0 : Math.Max(0, _selectedIndex - 1),
                    Key.Down => _selectedIndex < 0 ? 0 : Math.Min(_items.Count - 1, _selectedIndex + 1),
                    Key.Home => 0,
                    Key.End => _items.Count - 1,
                    Key.PageUp => Math.Max(0, (_selectedIndex < 0 ? 0 : _selectedIndex) - rowsVisible),
                    _ => Math.Min(_items.Count - 1, (_selectedIndex < 0 ? 0 : _selectedIndex) + rowsVisible),
                };
                Select(target, additive: false, rangeExtend: multi && e.HasShift);
                e.Handled = true;
                break;
            }
            case Key.A when e.HasControl && multi:
                SetSelectedIndices(Enumerable.Range(0, _items.Count));
                EnsureVisible(_selectedIndex);
                e.Handled = true;
                break;
            case Key.Enter when _selectedIndex >= 0:
                ItemActivated?.Invoke(this, _selectedIndex);
                e.Handled = true;
                break;
        }
        if (e.Handled) EnsureVisible(_selectedIndex);
        base.OnKeyDown(e);
    }

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        var metrics = UiServices.TextMetrics;
        if (metrics == null) return;
        var content = ContentFrame;
        var rh = EffectiveRowHeight(theme);
        var rowsVisible = Math.Max(1, (int)((content.Height - 8) / rh));

        _offset = Math.Clamp(_offset, 0, Math.Max(0, _items.Count - rowsVisible));
        canvas.PushClip(content);

        // Virtualization: only the visible window of rows is touched.
        for (var i = _offset; i < Math.Min(_items.Count, _offset + rowsVisible); i++)
        {
            var y = content.Y + 4 + (i - _offset) * rh;
            var rowRect = new Rect(content.X, y, content.Width, rh);
            var isSelected = IsSelected(i);
            if (isSelected)
                canvas.FillRoundedRect(rowRect, Math.Min(4, theme.CornerRadius), i == _selectedIndex ? theme.Selection : theme.Selection.WithAlphaF(0.6));
            else if (_isHovered)
            {
                var localRow = RowAt(new Point(content.X, y + rh / 2));
                if (localRow == i) canvas.FillRoundedRect(rowRect, Math.Min(4, theme.CornerRadius), theme.SurfaceHover);
            }
            var color = isSelected ? theme.Text : theme.Text.WithAlphaF(0.92);
            canvas.DrawText(TextOf(_items[i]), new Rect(rowRect.X + 10, rowRect.Y, rowRect.Width - 20, rh), theme.BodyFont, color, TextAlignment.Start, ellipsize: true);
        }
        canvas.PopClip();

        // Simple scrollbar when overflowing.
        if (_items.Count > rowsVisible)
        {
            var trackH = content.Height - 8;
            var thumbH = Math.Max(24, trackH * (rowsVisible / (double)_items.Count));
            var ratio = _items.Count - rowsVisible <= 0 ? 0 : _offset / (double)(_items.Count - rowsVisible);
            var thumb = new Rect(content.Right - 6, content.Y + 4 + (trackH - thumbH) * ratio, 5, thumbH);
            canvas.FillRoundedRect(thumb, 2.5, theme.Border);
        }
    }
}
/// <summary>
/// A dropdown selector. Clicking opens a popup list; arrow keys navigate, Enter selects,
/// Escape closes.
/// </summary>
public class ComboBox : Widget
{
    IReadOnlyList<object?> _items = [];
    int _selectedIndex = -1;
    PopupList? _popup;

    /// <summary>Creates an empty combo box.</summary>
    public ComboBox() => Focusable = true;

    /// <summary>Creates a combo box from items.</summary>
    public ComboBox(IReadOnlyList<object?> items) : this()
    {
        _items = items;
        if (items is System.Collections.Specialized.INotifyCollectionChanged incc)
            incc.CollectionChanged += (_, __) => OnItemsChanged();
    }

    /// <summary>Item source; <c>INotifyCollectionChanged</c> collections auto-refresh.</summary>
    public IReadOnlyList<object?> Items
    {
        get => _items;
        set
        {
            if (_items is System.Collections.Specialized.INotifyCollectionChanged old)
                old.CollectionChanged -= ItemsChangedHandler;
            _items = value ?? [];
            if (_items is System.Collections.Specialized.INotifyCollectionChanged @new)
                @new.CollectionChanged += ItemsChangedHandler;
            OnItemsChanged();
        }
    }

    void ItemsChangedHandler(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) => OnItemsChanged();

    void OnItemsChanged()
    {
        _selectedIndex = Math.Min(_selectedIndex, _items.Count - 1);
        InvalidateLayout();
    }

    /// <summary>Formats items into display text; default uses <c>ToString()</c>.</summary>
    public Func<object?, string>? DisplayText { get; set; }

    /// <summary>Selected row index, or -1 for no selection.</summary>
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            var v = Math.Clamp(value, -1, _items.Count - 1);
            if (_selectedIndex != v)
            {
                _selectedIndex = v;
                InvalidateRender();
                SelectionChanged?.Invoke(this, v);
            }
        }
    }

    /// <summary>The selected item, or null.</summary>
    public object? SelectedItem => _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : null;

    /// <summary>Gray hint shown when nothing is selected.</summary>
    public string? Placeholder { get; set; }

    /// <summary>Raised when the selection changes.</summary>
    public event Action<ComboBox, int>? SelectionChanged;

    string TextOf(object? item) => DisplayText != null ? DisplayText(item) : item?.ToString() ?? "";

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        var theme = Window?.Theme ?? UiServices.App?.Theme ?? new Theme();
        var metrics = UiServices.TextMetrics;
        var w = 60.0;
        if (metrics != null)
        {
            foreach (var item in _items)
                w = Math.Max(w, metrics.MeasureWidth(TextOf(item), theme.BodyFont) + 40);
        }
        var h = Math.Max(theme.ControlHeight, 28);
        if (double.IsPositiveInfinity(available.Width)) return new Size(Math.Max(120, w), h);
        return new Size(Math.Max(w, available.Width), h);
    }

    /// <inheritdoc />
    protected internal override void OnClick() => OpenPopup();

    /// <inheritdoc />
    protected internal override void OnKeyDown(KeyEvent e)
    {
        switch (e.Key)
        {
            case Key.Enter or Key.Down or Key.Up when _popup == null:
                OpenPopup();
                e.Handled = true;
                break;
            default:
                _popup?.HandleKey(e);
                if (_popup != null && e.Handled) { SelectedIndex = _popup.SelectedIndex; ClosePopup(); }
                break;
        }
    }

    void OpenPopup()
    {
        if (_popup != null || _items.Count == 0 || Window == null) return;
        _popup = new PopupList(_items.Select(TextOf).ToList())
        {
            SelectedIndex = _selectedIndex,
        };
        _popup.ItemSelected += (_, i) =>
        {
            SelectedIndex = i;
            ClosePopup();
        };
        var width = Math.Max(ContentFrame.Width, _popup.DesiredSize.Width);
        Window.Overlays.ShowPopup(_popup, Frame, popupWidth: width);
    }

    void ClosePopup()
    {
        if (_popup == null || Window == null) return;
        Window.Overlays.ClosePopup(_popup);
        _popup = null;
        InvalidateRender();
    }

    /// <summary>Closes the dropdown if open (e.g. when the window loses focus).</summary>
    public void CloseDropdown() => ClosePopup();

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        var metrics = UiServices.TextMetrics;
        if (metrics == null) return;
        var f = ContentFrame;
        var radius = Math.Min(theme.CornerRadius, 6);
        var fill = !IsEnabled ? theme.Surface.Darken(0.35) : _isPressed ? theme.SurfaceActive : _isHovered ? theme.SurfaceHover : theme.Surface;
        canvas.FillRoundedRect(f, radius, fill);
        canvas.StrokeRoundedRect(f.Deflate(Thickness.All(0.5)), radius, 1, IsFocused ? theme.Accent : theme.Border);

        var label = _selectedIndex >= 0 && _selectedIndex < _items.Count ? TextOf(_items[_selectedIndex]) : Placeholder ?? "";
        var color = _selectedIndex >= 0 ? theme.Text : theme.TextMuted;
        canvas.DrawText(label, new Rect(f.X + 10, f.Y, f.Width - 32, f.Height), theme.BodyFont, color, TextAlignment.Start, ellipsize: true);

        // Chevron.
        var cx = f.Right - 16;
        var cy = f.Center.Y;
        canvas.DrawLine(new Point(cx - 4, cy - 2), new Point(cx, cy + 2), 1.5, theme.TextMuted);
        canvas.DrawLine(new Point(cx, cy + 2), new Point(cx + 4, cy - 2), 1.5, theme.TextMuted);
    }
}

/// <summary>
/// A floating list shown beneath a control (combo boxes) or at a position (context menus).
/// Managed by the window's <see cref="OverlayHost"/>.
/// </summary>
public class PopupList : Widget
{
    readonly List<string> _items;
    int _highlight;
    int _selectedIndex = -1;

    /// <summary>Creates a popup list from text items.</summary>
    public PopupList(IReadOnlyList<string> items)
    {
        _items = [.. items];
        Focusable = true;
    }

    /// <summary>Index of the highlighted row (keyboard/mouse hover).</summary>
    public int HighlightIndex
    {
        get => _highlight;
        set { var v = Math.Clamp(value, -1, _items.Count - 1); if (_highlight != v) { _highlight = v; InvalidateRender(); } }
    }

    /// <summary>Index of the selected row.</summary>
    public int SelectedIndex
    {
        get => _selectedIndex;
        set { var v = Math.Clamp(value, -1, _items.Count - 1); if (_selectedIndex != v) { _selectedIndex = v; InvalidateRender(); } }
    }

    /// <summary>Raised when the user picks an item.</summary>
    public event Action<PopupList, int>? ItemSelected;

    /// <summary>Raised when the user dismisses the popup without picking (Escape / outside click).</summary>
    public event Action<PopupList>? Dismissed;

    /// <summary>Raises the dismissed event (used by the overlay host when the popup is cancelled).</summary>
    public void RaiseDismissed() => Dismissed?.Invoke(this);

    /// <summary>Programmatically selects and fires <see cref="ItemSelected"/>.</summary>
    public void Choose(int index)
    {
        SelectedIndex = index;
        ItemSelected?.Invoke(this, index);
    }

    /// <summary>Handles arrow/enter/escape navigation (used by ComboBox).</summary>
    public void HandleKey(KeyEvent e)
    {
        switch (e.Key)
        {
            case Key.Up:
                HighlightIndex = _highlight < 0 ? _items.Count - 1 : Math.Max(0, _highlight - 1);
                e.Handled = true;
                break;
            case Key.Down:
                HighlightIndex = _highlight < 0 ? 0 : Math.Min(_items.Count - 1, _highlight + 1);
                e.Handled = true;
                break;
            case Key.Enter when _highlight >= 0:
                Choose(_highlight);
                e.Handled = true;
                break;
            case Key.Escape:
                Dismissed?.Invoke(this);
                e.Handled = true;
                break;
        }
    }

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        var theme = Window?.Theme ?? UiServices.App?.Theme ?? new Theme();
        var metrics = UiServices.TextMetrics;
        var w = 100.0;
        if (metrics != null)
            foreach (var item in _items)
                w = Math.Max(w, metrics.MeasureWidth(item, theme.BodyFont) + 30);
        return new Size(w, _items.Count * theme.RowHeight + 8);
    }

    /// <inheritdoc />
    protected internal override void OnMouseMove(MouseEvent e)
    {
        var theme = Window!.Theme;
        var f = ContentFrame;
        var row = (int)((e.Position.Y - f.Y - 4) / theme.RowHeight);
        HighlightIndex = row;
        e.Handled = true;
    }

    /// <inheritdoc />
    protected internal override void OnMouseDown(MouseEvent e)
    {
        var theme = Window!.Theme;
        var f = ContentFrame;
        var row = (int)((e.Position.Y - f.Y - 4) / theme.RowHeight);
        if (row >= 0 && row < _items.Count) Choose(row);
        e.Handled = true;
    }

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        var metrics = UiServices.TextMetrics;
        if (metrics == null) return;
        var f = ContentFrame;
        var radius = Math.Min(theme.CornerRadius, 6);
        canvas.FillRoundedRect(f, radius, theme.Surface);
        canvas.StrokeRoundedRect(f.Deflate(Thickness.All(0.5)), radius, 1, theme.Border);
        canvas.PushClip(f);
        for (var i = 0; i < _items.Count; i++)
        {
            var y = f.Y + 4 + i * theme.RowHeight;
            var rowRect = new Rect(f.X + 3, y, f.Width - 6, theme.RowHeight);
            if (i == _highlight) canvas.FillRoundedRect(rowRect, Math.Min(4, theme.CornerRadius), theme.SurfaceHover);
            if (i == _selectedIndex) canvas.FillRoundedRect(rowRect, Math.Min(4, theme.CornerRadius), theme.Selection);
            canvas.DrawText(_items[i], new Rect(rowRect.X + 8, rowRect.Y, rowRect.Width - 16, rowRect.Height), theme.BodyFont, theme.Text, TextAlignment.Start, ellipsize: true);
        }
        canvas.PopClip();
    }
}
