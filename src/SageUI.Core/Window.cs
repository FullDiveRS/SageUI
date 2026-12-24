namespace SageUI;

/// <summary>
/// A top-level application window. Hosts the content widget tree, keyboard focus, overlays
/// (dialogs, popups, toasts, tooltips) and the render pipeline.
/// </summary>
public sealed class Window : IDisposable
{
    readonly App _app;

    /// <summary>The platform window backend powering this window.</summary>
    public IWindowBackend Backend { get; }
    Widget? _content;
    Widget? _focused;
    Widget? _hovered;
    Widget? _pressed;
    bool _layoutDirty = true;
    bool _renderDirty = true;
    bool _animating;
    bool _closed;

    internal OverlayHost OverlaysInternal;

    internal Window(App app, WindowSpec spec, IWindowBackend backend)
    {
        _app = app;
        Backend = backend;
        OverlaysInternal = new OverlayHost(this);
        backend.Resized += size => { _layoutDirty = true; InvalidateRender(); Resized?.Invoke(this, size); };
        backend.CloseRequested += () => Close();
        backend.KeyDown += HandleKeyDown;
        backend.KeyUp += HandleKeyUp;
        backend.TextInput += HandleTextInput;
        backend.MouseDown += HandleMouseDown;
        backend.MouseUp += HandleMouseUp;
        backend.MouseMove += HandleMouseMove;
        backend.Wheel += HandleWheel;
        if (spec.Title.Length > 0) backend.Title = spec.Title;
        if (!spec.Hidden) backend.IsVisible = true;
    }

    // ── Properties ───────────────────────────────────────────────────────────

    /// <summary>The application this window belongs to.</summary>
    public App App => _app;

    /// <summary>The active theme (window override or the app theme).</summary>
    public Theme Theme => ThemeOverride ?? _app.Theme;

    /// <summary>Per-window theme override, or null to use the app theme.</summary>
    public Theme? ThemeOverride { get; set; }

    /// <summary>Current client size.</summary>
    public Size ClientSize => Backend.ClientSize;

    /// <summary>Window title.</summary>
    public string Title
    {
        get => Backend.Title;
        set => Backend.Title = value;
    }

    /// <summary>The root content widget.</summary>
    public Widget? Content
    {
        get => _content;
        set
        {
            if (_content == value) return;
            if (_content != null)
            {
                _content.DetachTree();
            }
            _content = value;
            if (value != null) value.AttachTree(this);
            if (_focused != null && value != null && !_focused.IsFocused)
                _focused = null;
            InvalidateLayout();
        }
    }

    /// <summary>The overlay host for dialogs, popups, toasts and tooltips.</summary>
    public OverlayHost Overlays => OverlaysInternal;

    /// <summary>The widget currently holding keyboard focus, or null.</summary>
    public Widget? Focused => _focused;

    /// <summary>Whether the window was closed.</summary>
    public bool IsClosed => _closed;

    /// <summary>Raised after the window's client size changed.</summary>
    public event Action<Window, Size>? Resized;

    /// <summary>Raised when the window is about to close (title bar X or <see cref="Close"/>).</summary>
    public event Action<Window>? Closing;

    // ── Focus ────────────────────────────────────────────────────────────────

    /// <summary>Gives keyboard focus to a focusable widget (or clears focus with null).</summary>
    public void Focus(Widget? widget)
    {
        if (_focused == widget) return;
        if (widget != null && !widget.Focusable) return;
        var old = _focused;
        _focused = widget;
        old?.RaiseLostFocus();
        _focused?.RaiseGotFocus();
        InvalidateRender();
    }

    /// <summary>Moves focus to the next (or previous) focusable widget in tree order.</summary>
    public bool MoveFocus(bool forward = true)
    {
        var focusables = _content?.Focusables().ToList();
        if (focusables == null || focusables.Count == 0) return false;
        var idx = _focused != null ? focusables.IndexOf(_focused) : -1;
        var next = forward
            ? focusables[(idx + 1) % focusables.Count]
            : focusables[(idx - 1 + focusables.Count) % focusables.Count];
        Focus(next);
        return true;
    }

    // ── Layout & rendering ───────────────────────────────────────────────────

    /// <summary>Requests a full layout pass on the next frame.</summary>
    public void InvalidateLayout()
    {
        _layoutDirty = true;
        InvalidateRender();
    }

    /// <summary>Requests a repaint on the next frame.</summary>
    public void InvalidateRender()
    {
        if (!_renderDirty) Backend.Invalidate();
        _renderDirty = true;
    }

    /// <summary>Requests another frame right after this one (animations, caret blink).</summary>
    public void RequestAnimationFrame()
    {
        if (!_animating) Backend.Invalidate();
        _animating = true;
    }

    internal bool NeedsRender => _renderDirty || _layoutDirty || _animating;

    /// <summary>
    /// Lays out (if dirty) and renders one frame into the window's render target.
    /// Public for test harnesses and screenshot capture.
    /// </summary>
    public void RenderFrame()
    {
        if (_closed) return;
        if (_layoutDirty) DoLayout();
        var cs = Backend.ClientSize;
        if (cs.IsEmpty) { _renderDirty = false; _animating = false; return; }
        // Clear dirty flags up front: widgets that request another frame during render
        // (indeterminate progress bars, caret blink, toasts) keep the loop going.
        _renderDirty = false;
        _animating = false;
        Backend.RenderTarget.Render(cs, canvas =>
        {
            canvas.Clear(Theme.Background);
            _content?.Render(canvas, Theme);
            OverlaysInternal.Render(canvas, Theme);
        });
    }

    void DoLayout()
    {
        var cs = Backend.ClientSize;
        if (_content != null)
        {
            _content.Measure(cs);
            _content.Arrange(new Rect(0, 0, cs.Width, cs.Height));
        }
        _layoutDirty = false;
        _renderDirty = true;
    }

    // ── Input handling ───────────────────────────────────────────────────────

    void HandleKeyDown(KeyEvent e)
    {
        if (OverlaysInternal.HandleKey(e))
        {
            InvalidateRender();
            return;
        }
        // Bubble from the focused widget up the ancestor chain.
        for (var cur = _focused; cur != null && !e.Handled; cur = cur.Parent)
            cur.RaiseKeyDown(e);
        // Window-level handling.
        if (!e.Handled)
        {
            switch (e.Key)
            {
                case Key.Tab:
                    MoveFocus(!e.HasShift);
                    e.Handled = true;
                    break;
                case Key.Enter or Key.Space when _focused is { } f && !f.Focusable:
                    // Nothing.
                    break;
            }
        }
        InvalidateRender();
    }

    void HandleKeyUp(KeyEvent e)
    {
        for (var cur = _focused; cur != null && !e.Handled; cur = cur.Parent)
            cur.RaiseKeyUp(e);
        InvalidateRender();
    }

    void HandleTextInput(TextInputEventArgs e)
    {
        if (OverlaysInternal.HandleTextInput(e))
        {
            InvalidateRender();
            return;
        }
        for (var cur = _focused; cur != null && !e.Handled; cur = cur.Parent)
            cur.RaiseTextInput(e);
        InvalidateRender();
    }

    void HandleMouseDown(MouseEvent e)
    {
        if (OverlaysInternal.HandleMouseDown(e))
        {
            InvalidateRender();
            return;
        }
        var hit = _content?.HitTest(e.Position);
        _pressed = hit;
        if (hit != null)
        {
            hit.SetPressed(true);
            if (hit.Focusable) Focus(hit);
            hit.RaiseMouseDown(e);
        }
        else
        {
            Focus(null);
        }
        HideTooltip();
        InvalidateRender();
    }

    void HandleMouseUp(MouseEvent e)
    {
        if (OverlaysInternal.HandleMouseUp(e))
        {
            InvalidateRender();
            return;
        }
        var pressed = _pressed;
        _pressed = null;
        if (pressed != null)
        {
            pressed.SetPressed(false);
            pressed.RaiseMouseUp(e);
            var hit = _content?.HitTest(e.Position);
            if (hit == pressed) pressed.RaiseClick();
        }
        InvalidateRender();
    }

    void HandleMouseMove(MouseEvent e)
    {
        // Overlays take priority for move events (popup highlighting, dialogs).
        if (OverlaysInternal.HandleMouseMove(e))
        {
            InvalidateRender();
            return;
        }

        // Hover tracking only when nothing is pressed.
        if (_pressed == null)
        {
            var newHover = _content?.HitTest(e.Position);
            if (!ReferenceEquals(newHover, _hovered))
            {
                _hovered?.SetHovered(false);
                _hovered = newHover;
                _hovered?.SetHovered(true);
                HideTooltip();
                if (_hovered?.Tooltip is { } tip)
                    OverlaysInternal.ScheduleTooltip(tip, e.Position);
            }
        }
        _pressed?.RaiseMouseMove(e);
        InvalidateRender();
    }

    void HandleWheel(WheelEventArgs e)
    {
        if (OverlaysInternal.HandleWheel(e))
        {
            InvalidateRender();
            return;
        }
        // Wheel events bubble from the hit widget up to ancestors (ScrollViewer consumes them).
        for (var cur = _content?.HitTest(e.Position); cur != null && !e.Handled; cur = cur.Parent)
            cur.RaiseWheel(e);
        InvalidateRender();
    }

    internal void HideTooltip() => OverlaysInternal.HideTooltip();

    // ── Lifetime ─────────────────────────────────────────────────────────────

    /// <summary>Closes the window (raises <see cref="Closing"/>, disposes the backend and removes it from the app).</summary>
    public void Close()
    {
        if (_closed) return;
        _closed = true;
        Closing?.Invoke(this);
        OverlaysInternal.ClearAll();
        _app.RemoveWindow(this);
        Backend.Dispose();
    }

    /// <summary>Shows a hidden window.</summary>
    public void Show() => Backend.IsVisible = true;

    /// <inheritdoc />
    public void Dispose() => Close();

    /// <summary>Schedules an action to run on a future frame (thread-unsafe convenience for <see cref="App.Invoke"/>).</summary>
    public void Invoke(Action action) => _app.Invoke(action);

    /// <inheritdoc />
    public override string ToString() => $"Window({Backend.Title}, {ClientSize})";
}
