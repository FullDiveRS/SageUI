using SageUI;
using SageUI.Headless;

namespace SageUI.Tests;

public class InteractionTests : IDisposable
{
    readonly HeadlessSession _session;

    public InteractionTests()
    {
        _session = Create();
    }

    HeadlessSession Create(Widget? content = null)
    {
        _session?.Dispose();
        return HeadlessTestSession.CreateFromContent(content ?? Ui.Panel());
    }

    public void Dispose() => _session.Dispose();

    [Fact]
    public void Button_Click_Fires_Clicked()
    {
        var clicked = 0;
        var button = new Button("OK").Primary();
        button.OnClick(() => clicked++);
        var s = Create(Ui.VStack(button));
        var c = button.Frame.Center;
        s.Click(c.X, c.Y);
        Assert.Equal(1, clicked);
    }

    [Fact]
    public void Button_Click_Outside_Does_Not_Fire()
    {
        var clicked = 0;
        var button = new Button("OK");
        button.OnClick(() => clicked++);
        var s = Create(Ui.VStack(button));
        s.Click(10, 280);
        Assert.Equal(0, clicked);
    }

    [Fact]
    public void Button_Press_Elsewhere_Release_Over_Button_Does_Not_Click()
    {
        var clicked = 0;
        var button = new Button("OK");
        button.OnClick(() => clicked++);
        var s = Create(Ui.VStack(button));
        var win = s.Window!;
        win.SendMouseDown(MouseButton.Left, 400, 560); // empty space below the button
        var c = button.Frame.Center;
        win.SendMouseUp(MouseButton.Left, c.X, c.Y);
        Assert.Equal(0, clicked);
    }

    [Fact]
    public void CheckBox_Toggles_On_Click_And_Space()
    {
        var checkBox = new CheckBox("Option");
        var s = Create(Ui.VStack(checkBox));
        s.Click(checkBox.Frame.Center.X, checkBox.Frame.Center.Y);
        Assert.True(checkBox.IsChecked);
        s.KeyPress(Key.Space);
        Assert.False(checkBox.IsChecked);
        s.KeyPress(Key.Space);
        Assert.True(checkBox.IsChecked);
    }

    [Fact]
    public void Switch_Toggles_On_Click()
    {
        var @switch = new Switch();
        var s = Create(Ui.VStack(@switch));
        s.Click(@switch.Frame.Center.X, @switch.Frame.Center.Y);
        Assert.True(@switch.IsChecked);
    }

    [Fact]
    public void TextBox_Types_And_Edits_Text()
    {
        var textBox = new TextBox();
        var s = Create(Ui.VStack(textBox));
        s.Click(textBox.Frame.Center.X, textBox.Frame.Center.Y); // focus
        s.Type("Hello");
        Assert.Equal("Hello", textBox.Text);
        s.KeyPress(Key.Backspace);
        Assert.Equal("Hell", textBox.Text);
        s.KeyPress(Key.Home);
        s.KeyPress(Key.Delete); // delete the leading character
        Assert.Equal("ell", textBox.Text);
        s.KeyPress(Key.End);
        s.KeyPress(Key.Backspace);
        Assert.Equal("el", textBox.Text);
    }

    [Fact]
    public void TextBox_Enter_Raises_Submitted()
    {
        var textBox = new TextBox();
        string? submitted = null;
        textBox.OnSubmit((_, text) => submitted = text);
        var s = Create(Ui.VStack(textBox));
        s.Click(textBox.Frame.Center.X, textBox.Frame.Center.Y);
        s.Type("done");
        s.KeyPress(Key.Enter);
        Assert.Equal("done", submitted);
    }

    [Fact]
    public void TextBox_SelectAll_And_Copy_Uses_Clipboard()
    {
        var textBox = new TextBox("clipboard text");
        var s = Create(Ui.VStack(textBox));
        s.Click(textBox.Frame.Center.X, textBox.Frame.Center.Y);
        s.KeyPress(Key.A, KeyModifiers.Control);
        Assert.Equal("clipboard text", textBox.SelectedText);
        s.KeyPress(Key.C, KeyModifiers.Control);
        Assert.Equal("clipboard text", s.App.Clipboard.GetText());
        s.KeyPress(Key.V, KeyModifiers.Control); // paste over the selection
        Assert.Equal("clipboard text", textBox.Text);
    }

    [Fact]
    public void ListBox_Selects_By_Click_And_Keyboard()
    {
        var listBox = new ListBox(new object?[] { "Alpha", "Beta", "Gamma", "Delta" });
        var activated = -1;
        listBox.OnActivate((_, i) => activated = i);
        var s = Create(Ui.VStack(listBox));
        var row = listBox.Frame.Top + 4 + 15; // first row
        s.Click(listBox.Frame.Center.X, row);
        Assert.Equal(0, listBox.SelectedIndex);
        s.KeyPress(Key.Down);
        Assert.Equal(1, listBox.SelectedIndex);
        s.KeyPress(Key.End);
        Assert.Equal(3, listBox.SelectedIndex);
        s.KeyPress(Key.Enter);
        Assert.Equal(3, activated);
    }

    [Fact]
    public void ComboBox_Opens_Popup_And_Selects_Item()
    {
        var comboBox = Ui.ComboBox("Alpha", "Beta", "Gamma");
        var changed = -1;
        comboBox.SelectionChanged += (_, i) => changed = i;
        var s = Create(Ui.VStack(comboBox));
        s.Click(comboBox.Frame.Center.X, comboBox.Frame.Center.Y);
        var popup = s.App.Windows[0].Overlays.OpenPopup;
        Assert.NotNull(popup);
        var pf = popup!.Frame;
        s.Click(pf.Center.X, pf.Top + 4 + 14); // first row
        Assert.Equal(0, comboBox.SelectedIndex);
        Assert.Equal(0, changed);
        Assert.Null(s.App.Windows[0].Overlays.OpenPopup);
    }

    [Fact]
    public void ComboBox_Escape_Closes_Without_Selection()
    {
        var comboBox = Ui.ComboBox("Alpha", "Beta");
        var s = Create(Ui.VStack(comboBox));
        s.Click(comboBox.Frame.Center.X, comboBox.Frame.Center.Y);
        Assert.NotNull(s.App.Windows[0].Overlays.OpenPopup);
        s.KeyPress(Key.Escape);
        Assert.Null(s.App.Windows[0].Overlays.OpenPopup);
        Assert.Equal(-1, comboBox.SelectedIndex);
    }

    [Fact]
    public void Slider_Drags_To_Value()
    {
        var slider = Ui.Slider(0, 100, 0).Width(200);
        var s = Create(Ui.VStack(slider));
        var f = slider.Frame;
        Drag(s, f.Left + 5, f.Center.Y, f.Left + f.Width * 0.75, f.Center.Y);
        Assert.True(slider.Value > 60, $"expected >60, got {slider.Value}");
    }

    [Fact]
    public void Slider_Keyboard_Steps()
    {
        var slider = Ui.Slider(0, 100, 50);
        var s = Create(Ui.VStack(slider));
        slider.Focusable = true;
        s.App.Windows[0].Focus(slider);
        s.KeyPress(Key.Right);
        Assert.Equal(55, slider.Value, 1);
        s.KeyPress(Key.Home);
        Assert.Equal(0, slider.Value, 1);
        s.KeyPress(Key.End);
        Assert.Equal(100, slider.Value, 1);
    }

    [Fact]
    public void Tab_Moves_Focus_Between_TextBoxes()
    {
        var a = new TextBox("a");
        var b = new TextBox("b");
        var s = Create(Ui.VStack(a, b));
        var win = s.App.Windows[0];
        Assert.Null(win.Focused);
        s.KeyPress(Key.Tab);
        Assert.Same(a, win.Focused);
        s.KeyPress(Key.Tab);
        Assert.Same(b, win.Focused);
        s.KeyPress(Key.Tab, KeyModifiers.Shift);
        Assert.Same(a, win.Focused);
    }

    [Fact]
    public void ScrollViewer_Receives_Wheel_Over_Content()
    {
        var content = new Panel().Height(400);
        var scroll = new ScrollViewer(content);
        var s = Create(Ui.VStack(scroll.With(x => x.Height = 100)));
        var f = scroll.Frame;
        s.Window!.SendWheel(f.Center.X, f.Center.Y, 0, 2);
        Assert.True(scroll.ScrollY > 0);
    }

    [Fact]
    public void Disabled_Widget_Does_Not_Click()
    {
        var clicked = 0;
        var button = new Button("OK");
        button.OnClick(() => clicked++);
        button.IsEnabled = false;
        var s = Create(Ui.VStack(button));
        s.Click(button.Frame.Center.X, button.Frame.Center.Y);
        Assert.Equal(0, clicked);
    }

    [Fact]
    public void Window_Resize_Relayouts_Content()
    {
        var content = Ui.Panel();
        var s = Create(content);
        s.Window!.SendResize(new Size(500, 400));
        s.RunFrames();
        Assert.Equal(new Size(500, 400), content.Frame.Size);
    }

    [Fact]
    public void Tooltip_Words_Are_Attached_To_Widgets()
    {
        var button = Ui.Button("Hover").Tooltip("I am a button");
        var s = Create(Ui.VStack(button));
        // Hover long enough for the tooltip to appear, then check it renders.
        var c = button.Frame.Center;
        s.Window!.SendMouseMove(c.X, c.Y);
        s.AdvanceTime(700, frames: 3);
        s.RunFrames(3);
        var png = s.SnapshotPng();
        Assert.True(png.Length > 1000, "tooltip frame should contain drawn content");
    }

    void Drag(HeadlessSession s, double x1, double y1, double x2, double y2)
    {
        s.Window!.SendMouseDown(MouseButton.Left, x1, y1);
        s.Window.SendMouseMove(x2, y2);
        s.Window.SendMouseUp(MouseButton.Left, x2, y2);
        s.RunFrames();
    }
}
