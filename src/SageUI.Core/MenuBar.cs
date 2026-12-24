namespace SageUI;

/// <summary>An entry of a <see cref="Menu"/> (action, checkable item or separator).</summary>
public sealed class MenuItem
{
    /// <summary>Creates an action item.</summary>
    public MenuItem(string text, Action<MenuItem>? command = null)
    {
        Text = text;
        Command = command;
    }

    private MenuItem(bool isSeparator) => IsSeparator = true;

    /// <summary>Item text.</summary>
    public string Text { get; set; }

    /// <summary>Invoked when the item is chosen.</summary>
    public Action<MenuItem>? Command { get; set; }

    /// <summary>Checked marker shown at the left edge.</summary>
    public bool IsChecked { get; set; }

    /// <summary>Whether this entry is a separator line.</summary>
    public bool IsSeparator { get; }

    /// <summary>Shortcut hint displayed on the right, e.g. "Ctrl+S" (informational).</summary>
    public string? Shortcut { get; set; }

    /// <summary>Whether the item is currently clickable.</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>Creates a separator entry.</summary>
    public static MenuItem Separator() => new(true);
}

/// <summary>A named group of menu items shown in a <see cref="MenuBar"/>.</summary>
public sealed class Menu
{
    readonly List<MenuItem> _items = [];

    /// <summary>Creates a menu with a title.</summary>
    public Menu(string title) => Title = title;

    /// <summary>Creates a menu with items.</summary>
    public Menu(string title, params MenuItem[] items) : this(title) => _items.AddRange(items);

    /// <summary>Menu title (e.g. "File").</summary>
    public string Title { get; set; }

    /// <summary>The items of this menu.</summary>
    public IReadOnlyList<MenuItem> Items => _items;

    /// <summary>Adds an item (or separator) and returns the menu.</summary>
    public Menu Add(MenuItem item)
    {
        _items.Add(item);
        return this;
    }

    /// <summary>Adds an action item; returns the menu for further chaining.</summary>
    public Menu AddItem(string text, Action<MenuItem>? command = null)
    {
        var item = new MenuItem(text, command);
        _items.Add(item);
        return this;
    }

    /// <summary>Adds a checkable item; returns the menu for further chaining.</summary>
    public Menu AddToggle(string text, bool isChecked, Action<MenuItem>? command = null)
    {
        var item = new MenuItem(text, command) { IsChecked = isChecked };
        _items.Add(item);
        return this;
    }
}

/// <summary>A horizontal menu bar with dropdown menus (File, Edit, …).</summary>
public class MenuBar : Widget
{
    readonly List<Menu> _menus = [];
    PopupList? _popup;
    int _openIndex = -1;
    int _hoverIndex = -1;

    /// <summary>Creates an empty menu bar.</summary>
    public MenuBar() { }

    /// <summary>Creates a menu bar with the given menus.</summary>
    public MenuBar(params Menu[] menus) => _menus.AddRange(menus);

    /// <summary>Menus of this bar.</summary>
    public IReadOnlyList<Menu> Menus => _menus;

    /// <summary>Adds a menu to the bar.</summary>
    public MenuBar Add(Menu menu)
    {
        _menus.Add(menu);
        InvalidateLayout();
        return this;
    }

    /// <summary>Convenience: adds a menu built from (title, action) pairs.</summary>
    public MenuBar Add(string title, params (string Text, Action<MenuItem> Command)[] items)
    {
        var menu = new Menu(title);
        foreach (var (text, cmd) in items) menu.AddItem(text, cmd);
        _menus.Add(menu);
        InvalidateLayout();
        return this;
    }

    /// <summary>Closes any open dropdown.</summary>
    public void CloseDropdown()
    {
        if (_popup != null && Window != null)
        {
            Window.Overlays.ClosePopup(_popup);
            _popup = null;
        }
        _openIndex = -1;
        InvalidateRender();
    }

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        var theme = Window?.Theme ?? UiServices.App?.Theme ?? new Theme();
        var metrics = UiServices.TextMetrics;
        double w = 4;
        if (metrics != null)
            foreach (var menu in _menus)
                w += metrics.MeasureWidth(menu.Title, theme.BodyFont) + 24;
        var h = theme.MenuBarHeight;
        if (double.IsPositiveInfinity(available.Width)) return new Size(Math.Max(200, w), h);
        return new Size(Math.Max(w, available.Width), h);
    }

    int MenuAt(Point p)
    {
        var metrics = UiServices.TextMetrics;
        var theme = Window!.Theme;
        if (metrics == null) return -1;
        var f = ContentFrame;
        var x = f.X + 4;
        for (var i = 0; i < _menus.Count; i++)
        {
            var w = metrics.MeasureWidth(_menus[i].Title, theme.BodyFont) + 24;
            if (p.X >= x && p.X < x + w) return i;
            x += w;
        }
        return -1;
    }

    Rect MenuRect(int index)
    {
        var metrics = UiServices.TextMetrics!;
        var theme = Window!.Theme;
        var f = ContentFrame;
        var x = f.X + 4;
        for (var i = 0; i < index; i++)
            x += metrics.MeasureWidth(_menus[i].Title, theme.BodyFont) + 24;
        var w = metrics.MeasureWidth(_menus[index].Title, theme.BodyFont) + 24;
        return new Rect(x, f.Y, w, f.Height);
    }

    void OpenMenu(int index)
    {
        CloseDropdown();
        if (Window == null || index < 0 || index >= _menus.Count) return;
        _openIndex = index;
        var menu = _menus[index];
        var items = menu.Items.Where(m => !m.IsSeparator).Select(m => m.Text).ToList();
        _popup = new PopupList(items);
        _popup.ItemSelected += (_, i) =>
        {
            var visible = menu.Items.Where(m => !m.IsSeparator).ToList();
            CloseDropdown();
            if (i >= 0 && i < visible.Count && visible[i].IsEnabled)
                visible[i].Command?.Invoke(visible[i]);
        };
        _popup.Dismissed += _ => CloseDropdown();
        Window.Overlays.ShowPopup(_popup, MenuRect(index));
        InvalidateRender();
    }

    /// <inheritdoc />
    protected internal override void OnMouseDown(MouseEvent e)
    {
        var i = MenuAt(e.Position);
        if (i >= 0)
        {
            if (_openIndex == i) CloseDropdown();
            else OpenMenu(i);
            e.Handled = true;
        }
        else CloseDropdown();
    }

    /// <inheritdoc />
    protected internal override void OnMouseMove(MouseEvent e)
    {
        var i = MenuAt(e.Position);
        if (i != _hoverIndex)
        {
            _hoverIndex = i;
            InvalidateRender();
        }
        // Sticky menus: dragging across the bar switches the open dropdown.
        if (_openIndex >= 0 && i >= 0 && i != _openIndex) OpenMenu(i);
    }

    /// <inheritdoc />
    protected internal override void OnMouseExited() => _hoverIndex = -1;

    /// <inheritdoc />
    protected internal override void OnKeyDown(KeyEvent e)
    {
        if (e.Key == Key.Escape && _openIndex >= 0)
        {
            CloseDropdown();
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        var metrics = UiServices.TextMetrics;
        if (metrics == null) return;
        var f = ContentFrame;
        canvas.FillRect(f, theme.Surface);
        canvas.DrawLine(new Point(f.X, f.Bottom - 0.5), new Point(f.Right, f.Bottom - 0.5), 1, theme.Border);

        var x = f.X + 4;
        for (var i = 0; i < _menus.Count; i++)
        {
            var title = _menus[i].Title;
            var w = metrics.MeasureWidth(title, theme.BodyFont) + 24;
            var itemRect = new Rect(x, f.Y, w, f.Height);
            if (i == _openIndex || i == _hoverIndex)
                canvas.FillRoundedRect(itemRect, Math.Min(4, theme.CornerRadius), i == _openIndex ? theme.SurfaceActive : theme.SurfaceHover);
            canvas.DrawText(title, itemRect, theme.BodyFont, theme.Text, TextAlignment.Center, ellipsize: true);
            x += w;
        }
    }
}

/// <summary>A bottom status bar: muted labels on the left and right of a surface strip.</summary>
public class StatusBar : Widget
{
    readonly StackPanel _left = new(Orientation.Horizontal, 12);
    readonly StackPanel _right = new(Orientation.Horizontal, 12);

    /// <summary>Creates an empty status bar.</summary>
    public StatusBar()
    {
        AddChildCore(_left);
        AddChildCore(_right);
        HorizontalAlignment = HorizontalAlignment.Stretch;
    }

    /// <summary>Adds a text item on the left side.</summary>
    public Label AddLeft(string text)
    {
        var label = new Label(text) { IsMuted = true };
        _left.Add(label);
        return label;
    }

    /// <summary>Adds a widget on the left side.</summary>
    public T AddLeft<T>(T widget) where T : Widget
    {
        _left.Add(widget);
        return widget;
    }

    /// <summary>Adds a text item on the right side.</summary>
    public Label AddRight(string text)
    {
        var label = new Label(text) { IsMuted = true };
        _right.Add(label);
        return label;
    }

    /// <summary>Adds a widget on the right side.</summary>
    public T AddRight<T>(T widget) where T : Widget
    {
        _right.Add(widget);
        return widget;
    }

    /// <summary>Clears both sides.</summary>
    public void Clear()
    {
        _left.Children.ToList().ForEach(c => c.RemoveFromParent());
        _right.Children.ToList().ForEach(c => c.RemoveFromParent());
    }

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        var theme = Window?.Theme ?? UiServices.App?.Theme ?? new Theme();
        var h = theme.StatusBarHeight;
        _left.Measure(new Size(available.Width, h));
        _right.Measure(new Size(available.Width, h));
        return new Size(available.Width, h);
    }

    /// <inheritdoc />
    protected override void CoreArrange(Rect content)
    {
        var theme = Window!.Theme;
        var h = theme.StatusBarHeight;
        var leftSize = _left.DesiredSize;
        _left.Arrange(new Rect(content.X + 10, content.Y + (h - leftSize.Height) / 2, leftSize.Width, h));
        var rightSize = _right.DesiredSize;
        _right.Arrange(new Rect(content.Right - rightSize.Width - 10, content.Y + (h - rightSize.Height) / 2, rightSize.Width, h));
    }

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        var f = ContentFrame;
        canvas.FillRect(f, theme.Surface);
        canvas.DrawLine(new Point(f.X, f.Y + 0.5), new Point(f.Right, f.Y + 0.5), 1, theme.Border);
        RenderChildren(canvas, theme);
    }
}
