namespace SageUI;

/// <summary>
/// Base class of everything visible in a SageUI application — layout containers and controls.
/// <para>
/// Layout contract: <see cref="Measure"/> computes how much space a widget wants
/// (<see cref="DesiredSize"/>, including <see cref="Margin"/>), and <see cref="Arrange"/> assigns
/// the final absolute frame (<see cref="Frame"/>, including <see cref="Margin"/>). Containers
/// override <see cref="CoreMeasure"/> and <see cref="CoreArrange"/> to position children; leaves
/// just draw in <see cref="Render"/>.
/// </para>
/// </summary>
public abstract class Widget
{
    Widget? _parent;
    Window? _window;
    readonly List<Widget> _children = [];

    Rect _frame = Rect.Empty;      // absolute, includes margin
    Size _desired = Size.Empty;    // includes margin
    protected internal bool _isHovered;
    protected internal bool _isPressed;

    bool _isVisible = true;
    bool _isEnabled = true;
    double _opacity = 1;
    double _width = double.NaN;
    double _height = double.NaN;
    double _minWidth, _minHeight;
    double _maxWidth = double.PositiveInfinity, _maxHeight = double.PositiveInfinity;
    Thickness _margin;
    HorizontalAlignment _hAlign = HorizontalAlignment.Stretch;
    VerticalAlignment _vAlign = VerticalAlignment.Stretch;
    Dock _dock;
    double _flex;

    string? _tooltip;
    string? _name;
    object? _tag;
    bool _focusable;
    bool _isAttached;
    Point? _absolutePosition;

    // ── Tree ─────────────────────────────────────────────────────────────────

    /// <summary>The parent widget, or null at the root of a window's content tree.</summary>
    public Widget? Parent => _parent;

    /// <summary>The window this widget is attached to, or null when not yet added.</summary>
    public Window? Window => _window;

    /// <summary>Child widgets in declaration order.</summary>
    public IReadOnlyList<Widget> Children => _children;

    /// <summary>Adds this widget to a parent (removing it from any previous parent first).</summary>
    public void AddTo(Widget parent)
    {
        if (parent == this) throw new InvalidOperationException("Cannot add a widget to itself.");
        _parent?.RemoveChildCore(this);
        parent.AddChildCore(this);
    }

    /// <summary>Removes this widget from its parent.</summary>
    public void RemoveFromParent()
    {
        _parent?.RemoveChildCore(this);
    }

    internal void AddChildCore(Widget child)
    {
        if (child._parent != null) child._parent.RemoveChildCore(child);
        child._parent = this;
        _children.Add(child);
        if (_isAttached) child.AttachTree(_window);
        InvalidateLayout();
    }

    internal void RemoveChildCore(Widget child)
    {
        if (_children.Remove(child))
        {
            child._parent = null;
            if (child._isAttached) child.DetachTree();
            InvalidateLayout();
        }
    }

    internal void AttachTree(Window? window)
    {
        if (_isAttached) return;
        _isAttached = true;
        _window = window;
        OnAttached(window);
        foreach (var c in _children) c.AttachTree(window);
    }

    internal void DetachTree()
    {
        if (!_isAttached) return;
        _isAttached = false;
        OnDetached();
        _window = null;
        foreach (var c in _children) c.DetachTree();
    }

    /// <summary>Called after the widget (and its children) became part of a window's tree.</summary>
    protected internal virtual void OnAttached(Window window) { }

    /// <summary>Called when the widget is removed from a window's tree.</summary>
    protected internal virtual void OnDetached() { }

    // ── Common properties ────────────────────────────────────────────────────

    /// <summary>Whether the widget is visible. Invisible widgets occupy no space.</summary>
    public bool IsVisible
    {
        get => _isVisible;
        set { if (_isVisible != value) { _isVisible = value; InvalidateLayout(); } }
    }

    /// <summary>Whether the widget responds to input. Disabled widgets render dimmed and cannot be hit.</summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        set { if (_isEnabled != value) { _isEnabled = value; InvalidateLayout(); } }
    }

    /// <summary>Opacity multiplier 0..1 applied while rendering this widget and its children.</summary>
    public double Opacity
    {
        get => _opacity;
        set { if (Math.Abs(_opacity - value) > 1e-9) { _opacity = Math.Clamp(value, 0, 1); InvalidateRender(); } }
    }

    /// <summary>Fixed width in pixels, or <see cref="double.NaN"/> for automatic sizing.</summary>
    public double Width
    {
        get => _width;
        set { if (_width != value) { _width = value; InvalidateLayout(); } }
    }

    /// <summary>Fixed height in pixels, or <see cref="double.NaN"/> for automatic sizing.</summary>
    public double Height
    {
        get => _height;
        set { if (_height != value) { _height = value; InvalidateLayout(); } }
    }

    /// <summary>Minimum width constraint.</summary>
    public double MinWidth
    {
        get => _minWidth;
        set { if (_minWidth != value) { _minWidth = value; InvalidateLayout(); } }
    }

    /// <summary>Minimum height constraint.</summary>
    public double MinHeight
    {
        get => _minHeight;
        set { if (_minHeight != value) { _minHeight = value; InvalidateLayout(); } }
    }

    /// <summary>Maximum width constraint.</summary>
    public double MaxWidth
    {
        get => _maxWidth;
        set { if (_maxWidth != value) { _maxWidth = value; InvalidateLayout(); } }
    }

    /// <summary>Maximum height constraint.</summary>
    public double MaxHeight
    {
        get => _maxHeight;
        set { if (_maxHeight != value) { _maxHeight = value; InvalidateLayout(); } }
    }

    /// <summary>Outer spacing added around the widget.</summary>
    public Thickness Margin
    {
        get => _margin;
        set { if (_margin != value) { _margin = value; InvalidateLayout(); } }
    }

    /// <summary>Horizontal placement inside the layout slot (containers honor this).</summary>
    public HorizontalAlignment HorizontalAlignment
    {
        get => _hAlign;
        set { if (_hAlign != value) { _hAlign = value; InvalidateLayout(); } }
    }

    /// <summary>Vertical placement inside the layout slot (containers honor this).</summary>
    public VerticalAlignment VerticalAlignment
    {
        get => _vAlign;
        set { if (_vAlign != value) { _vAlign = value; InvalidateLayout(); } }
    }

    /// <summary>Which edge this widget docks to inside a <see cref="DockPanel"/>.</summary>
    public Dock Dock
    {
        get => _dock;
        set { if (_dock != value) { _dock = value; InvalidateLayout(); } }
    }

    /// <summary>
    /// Flexible weight inside a stack: children with a positive weight share the stack's
    /// leftover space proportionally (like <c>*</c> in XAML). 0 = use natural size.
    /// </summary>
    public double Flex
    {
        get => _flex;
        set { if (_flex != value) { _flex = value; InvalidateLayout(); } }
    }

    /// <summary>Tooltip shown after hovering (and optionally by host platforms).</summary>
    public string? Tooltip
    {
        get => _tooltip;
        set => _tooltip = value;
    }

    /// <summary>Optional programmatic name (useful for tests and lookup).</summary>
    public string? Name
    {
        get => _name;
        set => _name = value;
    }

    /// <summary>Free-form data attached to the widget.</summary>
    public object? Tag
    {
        get => _tag;
        set => _tag = value;
    }

    /// <summary>Whether the widget can receive keyboard focus (Tab navigation).</summary>
    public bool Focusable
    {
        get => _focusable;
        set => _focusable = value;
    }

    /// <summary>
    /// Positions the widget at an absolute point inside containers that support it
    /// (<see cref="Panel"/>); coordinates are relative to the parent's content area.
    /// </summary>
    public Widget At(double x, double y)
    {
        _absolutePosition = new Point(x, y);
        InvalidateLayout();
        return this;
    }

    internal Point? AbsolutePosition => _absolutePosition;

    /// <summary>True while the mouse pointer is over the widget.</summary>
    public bool IsHovered => _isHovered;

    /// <summary>True while a mouse button is pressed down on the widget.</summary>
    public bool IsPressed => _isPressed;

    /// <summary>True when the widget currently holds keyboard focus.</summary>
    public bool IsFocused => _window?.Focused == this;

    // ── Layout state ─────────────────────────────────────────────────────────

    /// <summary>The final frame assigned by layout, in window coordinates (includes <see cref="Margin"/>).</summary>
    public Rect Frame => _frame;

    /// <summary>Size this widget wants (includes <see cref="Margin"/>); valid after measuring.</summary>
    public Size DesiredSize => _desired;

    /// <summary>The frame without the outer margin — where content is actually drawn.</summary>
    public Rect ContentFrame => _frame.Deflate(_margin);

    /// <summary>Requests a full layout pass on the next frame.</summary>
    protected internal void InvalidateLayout() => _window?.InvalidateLayout();

    /// <summary>Requests a repaint on the next frame.</summary>
    protected internal void InvalidateRender() => _window?.InvalidateRender();

    // ── Measure / arrange ────────────────────────────────────────────────────

    /// <summary>
    /// Computes the desired size given an available size. The result includes <see cref="Margin"/>,
    /// respects fixed Width/Height and Min/Max constraints, and never exceeds the available space
    /// when it is finite. Fixed sizes also constrain what children are offered, so wrapping content
    /// (labels, text areas) lays out at its final width already during measure.
    /// </summary>
    public Size Measure(Size available)
    {
        if (!IsVisible) return Size.Empty;
        var inner = available.Deflate(_margin);
        if (!double.IsNaN(_width) && !double.IsPositiveInfinity(inner.Width)) inner = inner.WithWidth(Math.Min(inner.Width, _width));
        if (!double.IsNaN(_height) && !double.IsPositiveInfinity(inner.Height)) inner = inner.WithHeight(Math.Min(inner.Height, _height));
        var desired = CoreMeasure(inner);
        if (!double.IsNaN(_width)) desired = desired.WithWidth(_width);
        if (!double.IsNaN(_height)) desired = desired.WithHeight(_height);
        desired = new Size(
            Math.Clamp(desired.Width, _minWidth, _maxWidth),
            Math.Clamp(desired.Height, _minHeight, _maxHeight));
        // Never exceed what is offered.
        if (!double.IsPositiveInfinity(inner.Width)) desired = desired.WithWidth(Math.Min(desired.Width, inner.Width));
        if (!double.IsPositiveInfinity(inner.Height)) desired = desired.WithHeight(Math.Min(desired.Height, inner.Height));
        _desired = desired.Inflate(_margin);
        return _desired;
    }

    /// <summary>Assigns the final frame (window coordinates, includes margin) and arranges children.</summary>
    public void Arrange(Rect frame)
    {
        _frame = frame;
        CoreArrange(frame.Deflate(_margin));
    }

    /// <summary>Overridden by containers to compute their desired size. Available space already excludes the margin.</summary>
    protected virtual Size CoreMeasure(Size available) => Size.Empty;

    /// <summary>Overridden by containers to position children inside the content rectangle (window coordinates).</summary>
    protected virtual void CoreArrange(Rect content) { }

    // ── Rendering ────────────────────────────────────────────────────────────

    /// <summary>Draws the widget. Containers draw themselves then their children.</summary>
    public virtual void Render(ICanvas canvas, Theme theme)
    {
        RenderChildren(canvas, theme);
    }

    /// <summary>Renders all visible children (call from container overrides).</summary>
    protected void RenderChildren(ICanvas canvas, Theme theme)
    {
        foreach (var child in _children)
        {
            if (!child.IsVisible) continue;
            var saved = child.Opacity < 1 ? canvas.Opacity : -1;
            if (child.Opacity < 1) canvas.Opacity = canvas.Opacity * child.Opacity;
            child.Render(canvas, theme);
            if (saved >= 0) canvas.Opacity = saved;
        }
    }

    /// <summary>Resolves the widget's fill color: background override, else theme surface.</summary>
    protected Color ResolveBackground(Theme theme, Color? own)
    {
        if (!IsEnabled) return (own ?? theme.Surface).Darken(0.35);
        return own ?? theme.Surface;
    }

    // ── Hit testing ──────────────────────────────────────────────────────────

    /// <summary>
    /// Returns the topmost visible, enabled widget containing the window-space point, or null.
    /// Containers with clipped content (e.g. <see cref="ScrollViewer"/>) override this.
    /// </summary>
    public virtual Widget? HitTest(Point p)
    {
        if (!IsVisible || !IsEnabled || !_frame.Contains(p)) return null;
        for (var i = _children.Count - 1; i >= 0; i--)
        {
            var hit = _children[i].HitTest(p);
            if (hit != null) return hit;
        }
        return this;
    }

    // ── Input events ─────────────────────────────────────────────────────────

    /// <summary>Raised when a mouse button is pressed on this widget.</summary>
    public event Action<Widget, MouseEvent>? MouseDown;
    /// <summary>Raised when a mouse button is released over this widget.</summary>
    public event Action<Widget, MouseEvent>? MouseUp;
    /// <summary>Raised when the mouse moves over this widget.</summary>
    public event Action<Widget, MouseEvent>? MouseMove;
    /// <summary>Raised when the pointer enters this widget.</summary>
    public event Action<Widget>? MouseEntered;
    /// <summary>Raised when the pointer leaves this widget.</summary>
    public event Action<Widget>? MouseExited;
    /// <summary>Raised on a full press+release over the same widget.</summary>
    public event Action<Widget>? Clicked;
    /// <summary>Raised when a key is pressed while this widget or a descendant holds focus.</summary>
    public event Action<Widget, KeyEvent>? KeyDown;
    /// <summary>Raised when a key is released.</summary>
    public event Action<Widget, KeyEvent>? KeyUp;
    /// <summary>Raised when the platform delivers text input to this widget.</summary>
    public event Action<Widget, TextInputEventArgs>? TextInput;
    /// <summary>Raised when the mouse wheel scrolls over this widget.</summary>
    public event Action<Widget, WheelEventArgs>? Wheel;
    /// <summary>Raised when the widget receives keyboard focus.</summary>
    public event Action<Widget>? GotFocus;
    /// <summary>Raised when the widget loses keyboard focus.</summary>
    public event Action<Widget>? LostFocus;

    internal void RaiseMouseDown(MouseEvent e) { MouseDown?.Invoke(this, e); OnMouseDown(e); }
    internal void RaiseMouseUp(MouseEvent e) { MouseUp?.Invoke(this, e); OnMouseUp(e); }
    internal void RaiseMouseMove(MouseEvent e) { MouseMove?.Invoke(this, e); OnMouseMove(e); }
    internal void RaiseClick() { Clicked?.Invoke(this); OnClick(); }
    internal void RaiseKeyDown(KeyEvent e) { KeyDown?.Invoke(this, e); OnKeyDown(e); }
    internal void RaiseKeyUp(KeyEvent e) { KeyUp?.Invoke(this, e); OnKeyUp(e); }
    internal void RaiseTextInput(TextInputEventArgs e) { TextInput?.Invoke(this, e); OnTextInput(e); }
    internal void RaiseWheel(WheelEventArgs e) { Wheel?.Invoke(this, e); OnWheel(e); }
    internal void RaiseGotFocus() { GotFocus?.Invoke(this); OnGotFocus(); }
    internal void RaiseLostFocus() { LostFocus?.Invoke(this); OnLostFocus(); }

    internal void SetHovered(bool hovered)
    {
        if (_isHovered == hovered) return;
        _isHovered = hovered;
        InvalidateRender();
        if (hovered) OnMouseEntered(); else OnMouseExited();
        if (hovered) MouseEntered?.Invoke(this); else MouseExited?.Invoke(this);
    }

    internal void SetPressed(bool pressed)
    {
        if (_isPressed == pressed) return;
        _isPressed = pressed;
        InvalidateRender();
    }

    /// <summary>Virtual handler invoked before the bubbling event; set <c>e.Handled</c> to stop propagation.</summary>
    protected internal virtual void OnMouseDown(MouseEvent e) { }
    /// <summary>Virtual handler invoked before the bubbling event; set <c>e.Handled</c> to stop propagation.</summary>
    protected internal virtual void OnMouseUp(MouseEvent e) { }
    /// <summary>Virtual handler invoked before the bubbling event; set <c>e.Handled</c> to stop propagation.</summary>
    protected internal virtual void OnMouseMove(MouseEvent e) { }
    /// <summary>Called when the pointer enters the widget.</summary>
    protected internal virtual void OnMouseEntered() { }
    /// <summary>Called when the pointer leaves the widget.</summary>
    protected internal virtual void OnMouseExited() { }
    /// <summary>Called on a full click (press + release over the same widget).</summary>
    protected internal virtual void OnClick() { }
    /// <summary>Virtual handler invoked before the bubbling event; set <c>e.Handled</c> to stop propagation.</summary>
    protected internal virtual void OnKeyDown(KeyEvent e) { }
    /// <summary>Virtual handler invoked before the bubbling event; set <c>e.Handled</c> to stop propagation.</summary>
    protected internal virtual void OnKeyUp(KeyEvent e) { }
    /// <summary>Virtual handler invoked before the bubbling event; set <c>e.Handled</c> to stop propagation.</summary>
    protected internal virtual void OnTextInput(TextInputEventArgs e) { }
    /// <summary>Virtual handler invoked before the bubbling event; set <c>e.Handled</c> to stop propagation.</summary>
    protected internal virtual void OnWheel(WheelEventArgs e) { }
    /// <summary>Called when the widget gains keyboard focus.</summary>
    protected internal virtual void OnGotFocus() { }
    /// <summary>Called when the widget loses keyboard focus.</summary>
    protected internal virtual void OnLostFocus() { }

    // ── Lookups ──────────────────────────────────────────────────────────────

    /// <summary>Finds the first descendant with the given <see cref="Name"/>, or null.</summary>
    public Widget? Find(string name) =>
        Name == name ? this : _children.Select(c => c.Find(name)).FirstOrDefault(r => r != null);

    /// <summary>Walks this widget and all descendants in tree order.</summary>
    public IEnumerable<Widget> Descendants()
    {
        yield return this;
        foreach (var c in _children)
        {
            foreach (var d in c.Descendants()) yield return d;
        }
    }

    /// <summary>All focusable widgets in tree order (Tab navigation order).</summary>
    public IEnumerable<Widget> Focusables() => Descendants().Where(w => w.IsVisible && w.IsEnabled && w.Focusable);

    /// <summary>
    /// Writes the widget tree with measured/arranged geometry — debugging layout problems.
    /// Enable from the environment by setting SAGEUI_DEBUG_LAYOUT=1 on any sample.
    /// </summary>
    public void DebugDump(TextWriter writer, int indent = 0)
    {
        var pad = new string(' ', indent * 2);
        var name = string.IsNullOrEmpty(Name) ? "" : $" name='{Name}'";
        writer.WriteLine($"{pad}{GetType().Name}{name} frame={_frame} desired={_desired}");
        foreach (var c in _children) c.DebugDump(writer, indent + 1);
    }
}
