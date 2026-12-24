namespace SageUI;

/// <summary>Severity of a toast notification (colors its left edge).</summary>
public enum ToastSeverity { Info, Success, Warning, Error }

/// <summary>
/// Manages everything drawn above the window content: dropdown popups, modal dialogs,
/// toast notifications and hover tooltips. Also owns their input routing.
/// </summary>
public sealed class OverlayHost
{
    readonly Window _window;
    Widget? _popup;                 // dropdown (ComboBox, menu)
    Rect _popupAnchor;
    double _popupWidth;

    DialogHost? _modal;
    TaskCompletionSource<object?>? _modalTcs;
    object? _modalResult;

    Widget? _overlayPressed;

    readonly List<ToastEntry> _toasts = [];

    // Tooltip state
    string? _tooltipPending;
    Point _tooltipPos;
    long _tooltipShowAt;
    bool _tooltipVisible;

    internal OverlayHost(Window window) => _window = window;

    // ── Popups ───────────────────────────────────────────────────────────────

    /// <summary>Shows a dropdown popup anchored below (or above) the given rect.</summary>
    public void ShowPopup(Widget popup, Rect anchor, double popupWidth = 0)
    {
        ClosePopupInternal();
        _popup = popup;
        _popupAnchor = anchor;
        _popupWidth = popupWidth;
        if (popup is PopupList pl) pl.Dismissed += OnPopupDismissed;
        popup.AttachTree(_window);
        _window.InvalidateRender();
    }

    void OnPopupDismissed(PopupList pl) => ClosePopup(pl);

    /// <summary>Closes the given popup (if currently shown).</summary>
    public void ClosePopup(Widget popup)
    {
        if (_popup == popup) ClosePopupInternal();
    }

    void ClosePopupInternal()
    {
        if (_popup is PopupList pl) pl.Dismissed -= OnPopupDismissed;
        _popup?.DetachTree();
        _popup = null;
        _overlayPressed = null;
        _window.InvalidateRender();
    }

    /// <summary>The currently open popup, or null.</summary>
    public Widget? OpenPopup => _popup;

    /// <summary>Rectangle of the current modal dialog's surface, or null when no modal is open (diagnostics/tests).</summary>
    public Rect? ModalDialogRect => _modal?.DialogRect;

    /// <summary>Number of currently visible toasts (diagnostics/tests).</summary>
    public int ToastCount => _toasts.Count;

    /// <summary>Whether a modal dialog is currently open.</summary>
    public bool HasModal => _modal != null;

    // ── Modal dialogs ────────────────────────────────────────────────────────

    /// <summary>
    /// Opens a modal dialog and returns a task completed when it closes with the chosen
    /// button's value (see <see cref="DialogButton.Value"/>).
    /// </summary>
    public Task<object?> ShowDialogAsync(Dialog dialog)
    {
        ClosePopupInternal();
        if (_modal != null) throw new InvalidOperationException("Another modal dialog is already open.");
        _modalResult = null;
        _modalTcs = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _modal = new DialogHost(dialog, CompleteModal);
        _modal.AttachTree(_window);
        _window.InvalidateLayout();
        // Initial focus: first focusable widget in the dialog (or its primary button).
        var focusable = _modal.Focusables().FirstOrDefault(w => w is TextBox) ?? _modal.Focusables().FirstOrDefault(w => w is Button);
        if (focusable != null) _modal.FocusInternal(focusable);
        return _modalTcs.Task;
    }

    void CompleteModal(object? result)
    {
        _modal?.DetachTree();
        _modal = null;
        _overlayPressed = null;
        _window.InvalidateRender();
        _modalTcs?.TrySetResult(result);
    }

    /// <summary>Closes the current modal dialog with the given result.</summary>
    public void CloseModal(object? result)
    {
        _modalResult = result;
        CompleteModal(result);
    }

    // ── Toasts ───────────────────────────────────────────────────────────────

    /// <summary>Shows a toast notification in the bottom-right corner for (default) 3 seconds.</summary>
    public void ShowToast(string message, ToastSeverity severity = ToastSeverity.Info, TimeSpan? duration = null)
    {
        _toasts.Add(new ToastEntry(new ToastWidget(message, severity), _window.App.NowMilliseconds,
            (long)(duration ?? TimeSpan.FromSeconds(3)).TotalMilliseconds));
        _window.InvalidateRender();
    }

    // ── Tooltips ─────────────────────────────────────────────────────────────

    internal void ScheduleTooltip(string text, Point pos)
    {
        _tooltipPending = text;
        _tooltipPos = pos;
        _tooltipShowAt = _window.App.NowMilliseconds + 600;
        _tooltipVisible = false;
        _window.RequestAnimationFrame();
    }

    internal void HideTooltip()
    {
        if (_tooltipPending != null || _tooltipVisible)
        {
            _tooltipPending = null;
            _tooltipVisible = false;
            _window.InvalidateRender();
        }
    }

    internal void ClearAll()
    {
        ClosePopupInternal();
        _modal?.DetachTree();
        _modal = null;
        _modalTcs?.TrySetResult(null);
        _toasts.Clear();
        _tooltipPending = null;
        _tooltipVisible = false;
    }

    // ── Input routing ────────────────────────────────────────────────────────

    internal bool HandleMouseDown(MouseEvent e)
    {
        if (_modal != null)
        {
            var hit = _modal.HitTest(e.Position);
            _overlayPressed = hit;
            if (hit != null)
            {
                hit.SetPressed(true);
                if (hit.Focusable) _modal.FocusInternal(hit);
                hit.RaiseMouseDown(e);
            }
            return true; // modal blocks everything below
        }
        if (_popup != null)
        {
            var hit = _popup.HitTest(e.Position);
            if (hit != null)
            {
                _overlayPressed = hit;
                hit.SetPressed(true);
                hit.RaiseMouseDown(e);
                return true;
            }
            // Click outside the popup: dismiss it.
            if (_popup is PopupList pl) pl.RaiseDismissed();
            ClosePopupInternal();
            return true;
        }
        return false;
    }

    internal bool HandleMouseUp(MouseEvent e)
    {
        if (_modal != null || _popup != null)
        {
            var root = _modal ?? (Widget?)_popup;
            var pressed = _overlayPressed;
            _overlayPressed = null;
            if (pressed != null)
            {
                pressed.SetPressed(false);
                pressed.RaiseMouseUp(e);
                var hit = root.HitTest(e.Position);
                if (hit == pressed) pressed.RaiseClick();
            }
            else
            {
                var hit = root.HitTest(e.Position);
                hit?.RaiseMouseUp(e);
            }
            return true;
        }
        return false;
    }

    internal bool HandleMouseMove(MouseEvent e)
    {
        if (_modal != null)
        {
            var root = _modal ?? (Widget?)_popup;
            var target = _overlayPressed ?? root.HitTest(e.Position);
            target?.RaiseMouseMove(e);
            return true;
        }
        if (_popup != null && _popup.Frame.Contains(e.Position))
        {
            var target = _overlayPressed ?? _popup.HitTest(e.Position);
            target?.RaiseMouseMove(e);
            return true;
        }
        return false;
    }

    internal bool HandleKey(KeyEvent e)
    {
        if (_modal != null)
        {
            // Bubble within the dialog's focus chain.
            var focused = _modal.FocusedInternal;
            for (var cur = focused; cur != null && !e.Handled; cur = cur.Parent)
                cur.RaiseKeyDown(e);
            if (!e.Handled && e.Key == Key.Tab) _modal.MoveFocusInternal(!e.HasShift);
            if (!e.Handled && e.Key == Key.Escape) CompleteModal(null);
            return true;
        }
        if (_popup != null)
        {
            if (_popup is PopupList pl) pl.HandleKey(e);
            if (!e.Handled && e.Key == Key.Escape && _popup is PopupList pl2)
            {
                pl2.RaiseDismissed();
                e.Handled = true;
            }
            return true;
        }
        return false;
    }

    internal bool HandleTextInput(TextInputEventArgs e)
    {
        if (_modal != null)
        {
            var focused = _modal.FocusedInternal;
            for (var cur = focused; cur != null && !e.Handled; cur = cur.Parent)
                cur.RaiseTextInput(e);
            return true;
        }
        return false;
    }

    internal bool HandleWheel(WheelEventArgs e)
    {
        if (_modal != null) return true;
        if (_popup != null)
        {
            var hit = _popup.HitTest(e.Position);
            hit?.RaiseWheel(e);
            return true;
        }
        return false;
    }

    // ── Rendering ────────────────────────────────────────────────────────────

    internal void Render(ICanvas canvas, Theme theme)
    {
        var cs = _window.ClientSize;
        var now = _window.App.NowMilliseconds;

        // Modal: dim + centered dialog.
        if (_modal != null)
        {
            _modal.Measure(cs);
            _modal.Arrange(new Rect(0, 0, cs.Width, cs.Height));
            var saved = canvas.Opacity;
            canvas.Opacity = 0.45;
            canvas.FillRect(new Rect(0, 0, cs.Width, cs.Height), theme.Shadow);
            canvas.Opacity = saved;
            _modal.Render(canvas, theme);
        }

        // Popup below/above its anchor.
        if (_popup != null)
        {
            _popup.Measure(new Size(Math.Max(_popupWidth, _popupAnchor.Width), double.PositiveInfinity));
            var size = _popup.DesiredSize;
            var w = Math.Max(_popupWidth, size.Width);
            var h = size.Height;
            var x = Math.Clamp(_popupAnchor.X, 2, Math.Max(2, cs.Width - w - 2));
            var below = _popupAnchor.Bottom + h <= cs.Height - 2;
            var y = below ? _popupAnchor.Bottom : Math.Max(2, _popupAnchor.Y - h);
            _popup.Arrange(new Rect(x, y, w, h));
            _popup.Render(canvas, theme);
        }

        // Toasts: bottom-right stack.
        for (var i = _toasts.Count - 1; i >= 0; i--)
        {
            var t = _toasts[i];
            var age = now - t.CreatedAt;
            if (age >= t.DurationMs || t.Dismissed)
            {
                _toasts.RemoveAt(i);
                continue;
            }
            t.Widget.Measure(new Size(cs.Width - 40, double.PositiveInfinity));
            var ts = t.Widget.DesiredSize;
            var x = cs.Width - ts.Width - 16;
            var y = cs.Height - 16 - (ts.Height + 8) * (_toasts.Count - i);
            t.Widget.Arrange(new Rect(x, y, ts.Width, ts.Height));
            // Fade in/out.
            double opacity = 1;
            if (age < 150) opacity = age / 150.0;
            var remaining = t.DurationMs - age;
            if (remaining < 250) opacity = remaining / 250.0;
            if (opacity < 1) t.Widget.Opacity = opacity;
            t.Widget.Render(canvas, theme);
            _window.RequestAnimationFrame();
        }

        // Tooltip.
        if (!_tooltipVisible && _tooltipPending != null && now >= _tooltipShowAt)
            _tooltipVisible = true;
        if (_tooltipVisible && _tooltipPending is { } tip)
        {
            var metrics = UiServices.TextMetrics;
            if (metrics != null)
            {
                var size = metrics.Measure(tip, theme.SmallFont);
                var pad = Thickness.Hv(8, 5);
                var w = size.Width + pad.TotalWidth;
                var h = size.Height + pad.TotalHeight;
                var x = Math.Clamp(_tooltipPos.X + 12, 2, Math.Max(2, cs.Width - w - 2));
                var y = Math.Clamp(_tooltipPos.Y + 18, 2, Math.Max(2, cs.Height - h - 2));
                var rect = new Rect(x, y, w, h);
                canvas.FillRoundedRect(rect, 4, theme.TooltipBackground);
                canvas.StrokeRoundedRect(rect.Deflate(Thickness.All(0.5)), 4, 1, theme.Border);
                canvas.DrawText(tip, rect.Deflate(pad), theme.SmallFont, theme.TooltipText);
            }
        }
    }

    sealed record ToastEntry(ToastWidget Widget, long CreatedAt, long DurationMs)
    {
        public bool Dismissed;
    }

    /// <summary>Toast bubble widget (internal rendering piece).</summary>
    public sealed class ToastWidget : Widget
    {
        public ToastWidget(string message, ToastSeverity severity)
        {
            Message = message;
            Severity = severity;
            MaxToastWidth = 300;
        }

        /// <summary>Toast text.</summary>
        public string Message { get; set; }

        /// <summary>Severity (colors the accent edge).</summary>
        public ToastSeverity Severity { get; set; }

        /// <summary>Maximum toast width before wrapping.</summary>
        public double MaxToastWidth { get; set; }

        /// <inheritdoc />
        protected override Size CoreMeasure(Size available)
        {
            var metrics = UiServices.TextMetrics;
            var theme = Window?.Theme ?? UiServices.App?.Theme ?? new Theme();
            if (metrics == null) return new Size(220, 40);
            var maxW = Math.Min(MaxToastWidth, double.IsPositiveInfinity(available.Width) ? MaxToastWidth : available.Width);
            var lines = TextLayout.Wrap(Message, theme.BodyFont, maxW - 28, metrics);
            var lh = metrics.MeasureLineHeight(theme.BodyFont);
            var w = Math.Min(maxW, Math.Max(120, (lines.Count == 0 ? 0 : lines.Max(l => l.Width)) + 28));
            var h = lines.Count * lh + 16;
            return new Size(w, h);
        }

        /// <inheritdoc />
        public override void Render(ICanvas canvas, Theme theme)
        {
            var f = ContentFrame;
            var accent = Severity switch
            {
                ToastSeverity.Success => theme.Success,
                ToastSeverity.Warning => theme.Warning,
                ToastSeverity.Error => theme.Danger,
                _ => theme.Accent,
            };
            canvas.FillRoundedRect(f, 8, theme.TooltipBackground);
            canvas.StrokeRoundedRect(f.Deflate(Thickness.All(0.5)), 8, 1, theme.Border);
            canvas.FillRoundedRect(new Rect(f.X, f.Y, 4, f.Height), 2, accent);

            var metrics = UiServices.TextMetrics!;
            var lines = TextLayout.Wrap(Message, theme.BodyFont, f.Width - 28, metrics);
            var lh = metrics.MeasureLineHeight(theme.BodyFont);
            var y = f.Y + 8;
            canvas.PushClip(f);
            foreach (var line in lines)
            {
                canvas.DrawText(Message.Substring(line.Start, line.Length), new Rect(f.X + 16, y, f.Width - 24, lh), theme.BodyFont, theme.TooltipText);
                y += lh;
            }
            canvas.PopClip();
        }

        /// <inheritdoc />
        protected internal override void OnMouseDown(MouseEvent e)
        {
            // Click dismisses.
            var host = Window?.Overlays;
            e.Handled = true;
            if (host != null) host.DismissToast(this);
        }
    }

    internal void DismissToast(ToastWidget widget)
    {
        foreach (var t in _toasts.Where(t => t.Widget == widget)) t.Dismissed = true;
        _window.InvalidateRender();
    }
}

/// <summary>Internal widget hosting a modal dialog: centered surface with title, content and buttons.</summary>
public sealed class DialogHost : Widget
{
    readonly Dialog _dialog;
    readonly Action<object?> _complete;
    Widget? _focused;
    Label? _titleLabel;
    readonly StackPanel _buttonRow = new(Orientation.Horizontal, 8);
    bool _built;

    internal DialogHost(Dialog dialog, Action<object?> complete)
    {
        _dialog = dialog;
        _complete = complete;
    }

    internal Widget? FocusedInternal => _focused;

    internal void FocusInternal(Widget w) { _focused = w; }

    internal void MoveFocusInternal(bool forward)
    {
        var list = Focusables().ToList();
        if (list.Count == 0) return;
        var idx = _focused != null ? list.IndexOf(_focused) : -1;
        var next = list[(idx + (forward ? 1 : list.Count - 1)) % list.Count];
        _focused = next;
        next.RaiseGotFocus();
    }

    /// <summary>The hosted dialog.</summary>
    public Dialog Dialog => _dialog;

    /// <summary>The computed dialog surface rectangle (set during arrange).</summary>
    public Rect DialogRect { get; private set; }

    // Builds the dialog subtree once; CoreArrange only positions it.
    void Build()
    {
        if (_built) return;
        _built = true;
        var theme = Window?.Theme ?? UiServices.App?.Theme ?? new Theme();

        if (_dialog.Title.Length > 0)
        {
            _titleLabel = new Label(_dialog.Title) { FontWeight = FontWeight.SemiBold, FontSize = theme.SubHeaderFontSize };
            AddChildCore(_titleLabel);
        }
        if (_dialog.Content != null)
        {
            AddChildCore(_dialog.Content);
        }
        foreach (var b in _dialog.Buttons)
        {
            var btn = new Button(b.Label) { IsPrimary = b.IsPrimary, IsDanger = b.IsDanger, Width = 96 };
            btn.Clicked += _ =>
            {
                b.OnClick?.Invoke(b);
                _complete(b.Value);
            };
            _buttonRow.Add(btn);
        }
        if (_buttonRow.Children.Count > 0) AddChildCore(_buttonRow);
    }

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        Build();
        var theme = Window!.Theme;
        double h = 32; // top+bottom padding
        if (_titleLabel != null)
        {
            _titleLabel.Measure(new Size(_dialog.Width - 32, double.PositiveInfinity));
            h += _titleLabel.DesiredSize.Height + 12;
        }
        if (_dialog.Content != null)
        {
            _dialog.Content.Measure(new Size(_dialog.Width - 32, double.PositiveInfinity));
            h += _dialog.Content.DesiredSize.Height;
        }
        if (_buttonRow.Children.Count > 0) h += theme.ControlHeight;
        return new Size(_dialog.Width, Math.Max(96, h));
    }

    /// <inheritdoc />
    protected override void CoreArrange(Rect content)
    {
        Build();
        var theme = Window!.Theme;
        var size = DesiredSize.Deflate(Margin);
        var x = content.Center.X - size.Width / 2;
        var y = content.Center.Y - size.Height / 2;
        DialogRect = new Rect(x, y, size.Width, size.Height);
        var inner = DialogRect.Deflate(Thickness.All(16));
        double cy = inner.Y;

        if (_titleLabel?.Parent != null)
        {
            _titleLabel.Arrange(new Rect(inner.X, cy, inner.Width, _titleLabel.DesiredSize.Height));
            cy += _titleLabel.DesiredSize.Height + 12;
        }
        if (_dialog.Content?.Parent != null)
        {
            _dialog.Content.Arrange(new Rect(inner.X, cy, inner.Width, _dialog.Content.DesiredSize.Height));
            cy += _dialog.Content.DesiredSize.Height + 12;
        }
        if (_buttonRow.Parent != null)
        {
            var rowH = theme.ControlHeight;
            _buttonRow.Measure(new Size(inner.Width, rowH));
            // Right-align the button row inside the dialog.
            var rowW = Math.Min(inner.Width, _buttonRow.DesiredSize.Width);
            _buttonRow.Arrange(new Rect(inner.Right - rowW, inner.Bottom - rowH, rowW, rowH));
        }
    }

    /// <inheritdoc />
    public override Widget? HitTest(Point p)
    {
        if (!IsVisible || !IsEnabled || !DialogRect.Contains(p)) return null;
        for (var i = Children.Count - 1; i >= 0; i--)
        {
            var hit = Children[i].HitTest(p);
            if (hit != null) return hit;
        }
        return this;
    }

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        Build();
        var r = DialogRect;
        var radius = Math.Min(10, theme.CornerRadius + 2);
        canvas.FillRoundedRect(r, radius, theme.Surface);
        canvas.StrokeRoundedRect(r.Deflate(Thickness.All(0.5)), radius, 1, theme.Border);
        RenderChildren(canvas, theme);
    }
}

/// <summary>A modal dialog description: title, content widget and buttons.</summary>
public sealed class Dialog
{
    /// <summary>Dialog title (top of the dialog).</summary>
    public string Title { get; set; } = "";

    /// <summary>Content widget between title and buttons.</summary>
    public Widget? Content { get; set; }

    /// <summary>Dialog width (default 420).</summary>
    public double Width { get; set; } = 420;

    /// <summary>Buttons shown bottom-right.</summary>
    public List<DialogButton> Buttons { get; } = [];
}

/// <summary>A button of a <see cref="Dialog"/>.</summary>
public sealed class DialogButton
{
    /// <summary>Creates a dialog button.</summary>
    public DialogButton(string label, object? value = null, Action<DialogButton>? onClick = null)
    {
        Label = label;
        Value = value;
        OnClick = onClick;
    }

    /// <summary>Button caption.</summary>
    public string Label { get; set; }

    /// <summary>Value passed to the awaiting task when this button is clicked.</summary>
    public object? Value { get; set; }

    /// <summary>Extra action before the dialog closes.</summary>
    public Action<DialogButton>? OnClick { get; set; }

    /// <summary>Accent (primary) style.</summary>
    public bool IsPrimary { get; set; }

    /// <summary>Danger style.</summary>
    public bool IsDanger { get; set; }
}
