namespace SageUI;

/// <summary>
/// Fluent extension methods for composing widgets. Everything here is sugar over plain
/// properties and events — chain freely.
/// </summary>
public static class WidgetFluentExtensions
{
    /// <summary>Runs a configuration callback on the widget and returns it (escape hatch for chaining).</summary>
    public static T With<T>(this T widget, Action<T> configure) where T : Widget
    {
        configure(widget);
        return widget;
    }

    /// <summary>Sets the outer margin (uniform).</summary>
    public static T Margin<T>(this T widget, double all) where T : Widget
    {
        widget.Margin = Thickness.All(all);
        return widget;
    }

    /// <summary>Sets the outer margin (horizontal, vertical).</summary>
    public static T Margin<T>(this T widget, double horizontal, double vertical) where T : Widget
    {
        widget.Margin = Thickness.Hv(horizontal, vertical);
        return widget;
    }

    /// <summary>Sets the outer margin per side.</summary>
    public static T Margin<T>(this T widget, double left, double top, double right, double bottom) where T : Widget
    {
        widget.Margin = new Thickness(left, top, right, bottom);
        return widget;
    }

    /// <summary>Sets a fixed width.</summary>
    public static T Width<T>(this T widget, double width) where T : Widget
    {
        widget.Width = width;
        return widget;
    }

    /// <summary>Sets a fixed height.</summary>
    public static T Height<T>(this T widget, double height) where T : Widget
    {
        widget.Height = height;
        return widget;
    }

    /// <summary>Sets both fixed dimensions.</summary>
    public static T Size<T>(this T widget, double width, double height) where T : Widget
    {
        widget.Width = width;
        widget.Height = height;
        return widget;
    }

    /// <summary>Sets the tooltip text.</summary>
    public static T Tooltip<T>(this T widget, string text) where T : Widget
    {
        widget.Tooltip = text;
        return widget;
    }

    /// <summary>Sets the programmatic widget name (for <see cref="Widget.Find"/>).</summary>
    public static T Name<T>(this T widget, string name) where T : Widget
    {
        widget.Name = name;
        return widget;
    }

    /// <summary>Attaches free-form data to the widget.</summary>
    public static T Tag<T>(this T widget, object tag) where T : Widget
    {
        widget.Tag = tag;
        return widget;
    }

    /// <summary>Sets visibility.</summary>
    public static T Visible<T>(this T widget, bool visible) where T : Widget
    {
        widget.IsVisible = visible;
        return widget;
    }

    /// <summary>Sets enabled state.</summary>
    public static T Enabled<T>(this T widget, bool enabled) where T : Widget
    {
        widget.IsEnabled = enabled;
        return widget;
    }

    /// <summary>Makes the widget keyboard-focusable.</summary>
    public static T Focusable<T>(this T widget, bool focusable = true) where T : Widget
    {
        widget.Focusable = focusable;
        return widget;
    }

    /// <summary>Sets horizontal alignment.</summary>
    public static T AlignH<T>(this T widget, HorizontalAlignment align) where T : Widget
    {
        widget.HorizontalAlignment = align;
        return widget;
    }

    /// <summary>Sets vertical alignment.</summary>
    public static T AlignV<T>(this T widget, VerticalAlignment align) where T : Widget
    {
        widget.VerticalAlignment = align;
        return widget;
    }

    /// <summary>Sets the flex weight (stack leftover-space share; like XAML's star sizing).</summary>
    public static T Flex<T>(this T widget, double weight = 1) where T : Widget
    {
        widget.Flex = weight;
        return widget;
    }

    /// <summary>Subscribes to the click event (press + release over the same widget).</summary>
    public static T OnClick<T>(this T widget, Action<Widget> handler) where T : Widget
    {
        widget.Clicked += handler;
        return widget;
    }

    /// <summary>Subscribes to the click event without arguments.</summary>
    public static T OnClick<T>(this T widget, Action handler) where T : Widget
    {
        widget.Clicked += _ => handler();
        return widget;
    }

    /// <summary>Subscribes to key-down events.</summary>
    public static T OnKeyDown<T>(this T widget, Action<Widget, KeyEvent> handler) where T : Widget
    {
        widget.KeyDown += handler;
        return widget;
    }

    /// <summary>Subscribes to mouse-down events.</summary>
    public static T OnMouseDown<T>(this T widget, Action<Widget, MouseEvent> handler) where T : Widget
    {
        widget.MouseDown += handler;
        return widget;
    }

    /// <summary>Subscribes to mouse-up events.</summary>
    public static T OnMouseUp<T>(this T widget, Action<Widget, MouseEvent> handler) where T : Widget
    {
        widget.MouseUp += handler;
        return widget;
    }

    /// <summary>Subscribes to mouse-move events.</summary>
    public static T OnMouseMove<T>(this T widget, Action<Widget, MouseEvent> handler) where T : Widget
    {
        widget.MouseMove += handler;
        return widget;
    }

    /// <summary>Subscribes to mouse-wheel events.</summary>
    public static T OnWheel<T>(this T widget, Action<Widget, WheelEventArgs> handler) where T : Widget
    {
        widget.Wheel += handler;
        return widget;
    }

    /// <summary>Subscribes to text-input events.</summary>
    public static T OnTextInput<T>(this T widget, Action<Widget, TextInputEventArgs> handler) where T : Widget
    {
        widget.TextInput += handler;
        return widget;
    }

    /// <summary>Subscribes to focus-gained events.</summary>
    public static T OnFocus<T>(this T widget, Action<Widget> handler) where T : Widget
    {
        widget.GotFocus += handler;
        return widget;
    }

    /// <summary>Subscribes to focus-lost events.</summary>
    public static T OnBlur<T>(this T widget, Action<Widget> handler) where T : Widget
    {
        widget.LostFocus += handler;
        return widget;
    }

    // ── Container padding sugar ──────────────────────────────────────────────

    /// <summary>Sets inner padding on a stack (uniform).</summary>
    public static StackPanel Padding(this StackPanel w, double all) { w.Padding = Thickness.All(all); return w; }

    /// <summary>Sets inner padding on a stack (horizontal, vertical).</summary>
    public static StackPanel Padding(this StackPanel w, double horizontal, double vertical) { w.Padding = Thickness.Hv(horizontal, vertical); return w; }

    /// <summary>Sets inner padding on a dock panel (uniform).</summary>
    public static DockPanel Padding(this DockPanel w, double all) { w.Padding = Thickness.All(all); return w; }

    /// <summary>Sets inner padding on a grid (uniform).</summary>
    public static Grid Padding(this Grid w, double all) { w.Padding = Thickness.All(all); return w; }

    /// <summary>Sets inner padding on a panel (uniform).</summary>
    public static Panel Padding(this Panel w, double all) { w.Padding = Thickness.All(all); return w; }

    /// <summary>Sets inner padding on a scroll viewer (uniform).</summary>
    public static ScrollViewer Padding(this ScrollViewer w, double all) { w.Padding = Thickness.All(all); return w; }

    /// <summary>Adds a child to a panel and returns the panel for chaining.</summary>
    public static Panel Add(this Panel panel, Widget child)
    {
        panel.Add(child);
        return panel;
    }

    /// <summary>Adds a child to a stack and returns the stack for chaining.</summary>
    public static StackPanel Add(this StackPanel stack, Widget child)
    {
        stack.Add(child);
        return stack;
    }

    // ── Control-specific sugar ───────────────────────────────────────────────

    /// <summary>Subscribes to the button's click event.</summary>
    public static Button OnClick(this Button button, Action<Button> handler)
    {
        button.Click += handler;
        return button;
    }

    /// <summary>Marks a button as primary (accent fill).</summary>
    public static Button Primary(this Button button, bool primary = true)
    {
        button.IsPrimary = primary;
        return button;
    }

    /// <summary>Marks a button as danger (destructive fill).</summary>
    public static Button Danger(this Button button, bool danger = true)
    {
        button.IsDanger = danger;
        return button;
    }

    /// <summary>Sets the button caption.</summary>
    public static Button Text(this Button button, string text)
    {
        button.Text = text;
        return button;
    }

    /// <summary>Sets the label text.</summary>
    public static Label Text(this Label label, string text)
    {
        label.Text = text;
        return label;
    }

    /// <summary>Enables word wrapping on the label.</summary>
    public static Label Wrap(this Label label, bool wrap = true)
    {
        label.Wrap = wrap;
        return label;
    }

    /// <summary>Sets the label's font size.</summary>
    public static Label FontSize(this Label label, double size)
    {
        label.FontSize = size;
        return label;
    }

    /// <summary>Sets the label's text color.</summary>
    public static Label Color(this Label label, Color color)
    {
        label.TextColor = color;
        return label;
    }

    /// <summary>Sets the check box caption.</summary>
    public static CheckBox Text(this CheckBox checkBox, string text)
    {
        checkBox.Text = text;
        return checkBox;
    }

    /// <summary>Sets the checked state.</summary>
    public static CheckBox Checked(this CheckBox checkBox, bool isChecked = true)
    {
        checkBox.IsChecked = isChecked;
        return checkBox;
    }

    /// <summary>Subscribes to check-state changes.</summary>
    public static CheckBox OnChanged(this CheckBox checkBox, Action<CheckBox, bool> handler)
    {
        checkBox.CheckedChanged += handler;
        return checkBox;
    }

    /// <summary>Subscribes to switch state changes.</summary>
    public static Switch OnChanged(this Switch @switch, Action<Switch, bool> handler)
    {
        @switch.CheckedChanged += handler;
        return @switch;
    }

    /// <summary>Sets the switch state.</summary>
    public static Switch Checked(this Switch @switch, bool isChecked = true)
    {
        @switch.IsChecked = isChecked;
        return @switch;
    }

    /// <summary>Subscribes to slider value changes.</summary>
    public static Slider OnChanged(this Slider slider, Action<Slider, double> handler)
    {
        slider.ValueChanged += handler;
        return slider;
    }

    /// <summary>Sets the slider range.</summary>
    public static Slider Range(this Slider slider, double min, double max)
    {
        slider.Min = min;
        slider.Max = max;
        return slider;
    }

    /// <summary>Sets the slider value.</summary>
    public static Slider Value(this Slider slider, double value)
    {
        slider.Value = value;
        return slider;
    }

    /// <summary>Sets the placeholder text.</summary>
    public static TextBox Placeholder(this TextBox textBox, string placeholder)
    {
        textBox.Placeholder = placeholder;
        return textBox;
    }

    /// <summary>Marks the text box as read-only.</summary>
    public static TextBox ReadOnly(this TextBox textBox, bool readOnly = true)
    {
        textBox.IsReadOnly = readOnly;
        return textBox;
    }

    /// <summary>Marks the text box as a password field.</summary>
    public static TextBox Password(this TextBox textBox, bool password = true)
    {
        textBox.IsPassword = password;
        return textBox;
    }

    /// <summary>Subscribes to text changes.</summary>
    public static TextBox OnChanged(this TextBox textBox, Action<TextBox, string> handler)
    {
        textBox.TextChanged += handler;
        return textBox;
    }

    /// <summary>Subscribes to Enter submissions.</summary>
    public static TextBox OnSubmit(this TextBox textBox, Action<TextBox, string> handler)
    {
        textBox.Submitted += handler;
        return textBox;
    }

    /// <summary>Subscribes to list selection changes.</summary>
    public static ListBox OnSelect(this ListBox listBox, Action<ListBox, int> handler)
    {
        listBox.SelectionChanged += handler;
        return listBox;
    }

    /// <summary>Subscribes to double-click/Enter row activation.</summary>
    public static ListBox OnActivate(this ListBox listBox, Action<ListBox, int> handler)
    {
        listBox.ItemActivated += handler;
        return listBox;
    }

    /// <summary>Sets the progress value 0..1.</summary>
    public static ProgressBar Value(this ProgressBar bar, double value)
    {
        bar.Value = value;
        return bar;
    }

    /// <summary>Enables the animated indeterminate mode.</summary>
    public static ProgressBar Indeterminate(this ProgressBar bar, bool indeterminate = true)
    {
        bar.IsIndeterminate = indeterminate;
        return bar;
    }

    /// <summary>Sets the image fit mode.</summary>
    public static Image Fit(this Image image, ImageFit fit)
    {
        image.Fit = fit;
        return image;
    }
}

/// <summary>Control factories (single place to discover the whole widget set).</summary>
public static partial class Ui
{
    /// <summary>Creates a button with the given caption.</summary>
    public static Button Button(string text) => new(text);

    /// <summary>Creates a label with the given text.</summary>
    public static Label Label(string text) => new(text);

    /// <summary>Creates a text box (optionally with initial text).</summary>
    public static TextBox TextField(string text = "") => new(text);

    /// <summary>Creates a multi-line text area.</summary>
    public static TextArea TextArea(string text = "") => new(text);

    /// <summary>Creates a check box.</summary>
    public static CheckBox CheckBox(string text, bool isChecked = false) => new(text, isChecked);

    /// <summary>Creates a toggle switch.</summary>
    public static Switch Switch(bool isChecked = false) => new() { IsChecked = isChecked };

    /// <summary>Creates a slider.</summary>
    public static Slider Slider(double min = 0, double max = 100, double value = 0) =>
        new() { Min = min, Max = max, Value = value };

    /// <summary>Creates a progress bar.</summary>
    public static ProgressBar ProgressBar(double value = 0) => new(value);

    /// <summary>Creates a combo box.</summary>
    public static ComboBox ComboBox(params string[] items) => new(items);

    /// <summary>Creates a list box.</summary>
    public static ListBox ListBox(params string[] items) => new(items);

    /// <summary>Creates a panel.</summary>
    public static Panel Panel(params Widget[] children) => new(children);

    /// <summary>Creates a scrollable container.</summary>
    public static ScrollViewer Scroll(Widget content) => new(content);

    /// <summary>Creates a horizontal separator.</summary>
    public static Separator Separator() => new();

    /// <summary>Creates flexible empty space (fills leftover stack space).</summary>
    public static Spacer Spacer() => new();

    /// <summary>Creates an image from a file path.</summary>
    public static Image Image(string path) => new(path);
}
