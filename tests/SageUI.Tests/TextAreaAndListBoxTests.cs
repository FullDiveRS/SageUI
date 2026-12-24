using SageUI;
using SageUI.Headless;

namespace SageUI.Tests;

/// <summary>Tests for the v0.2 upgrades: TextArea selection/clipboard and ListBox multi-select/virtualization.</summary>
public class TextAreaAndListBoxTests : IDisposable
{
    HeadlessSession? _session;

    HeadlessSession Create(Widget content)
    {
        _session?.Dispose();
        _session = HeadlessTestSession.CreateFromContent(content);
        return _session;
    }

    public void Dispose() => _session?.Dispose();

    // ── TextArea v2 ──────────────────────────────────────────────────────────

    [Fact]
    public void TextArea_SelectAll_And_SelectedText()
    {
        var area = new TextArea("first line\nsecond line");
        var s = Create(Ui.VStack(area));
        s.Click(area.Frame.Center.X, area.Frame.Center.Y); // focus
        s.KeyPress(Key.A, KeyModifiers.Control);
        Assert.True(area.HasSelection);
        Assert.Equal("first line\nsecond line", area.SelectedText);
    }

    [Fact]
    public void TextArea_Shift_Arrows_Extend_Selection()
    {
        var area = new TextArea("hello world");
        var s = Create(Ui.VStack(area));
        s.Click(area.Frame.Center.X, area.Frame.Center.Y);
        s.KeyPress(Key.Home);
        s.KeyPress(Key.Right, KeyModifiers.Shift);
        s.KeyPress(Key.Right, KeyModifiers.Shift);
        s.KeyPress(Key.Right, KeyModifiers.Shift);
        s.KeyPress(Key.Right, KeyModifiers.Shift);
        s.KeyPress(Key.Right, KeyModifiers.Shift);
        Assert.Equal("hello", area.SelectedText);
        s.KeyPress(Key.Right); // collapse (no shift)
        Assert.False(area.HasSelection);
    }

    [Fact]
    public void TextArea_Mouse_Drag_Selects()
    {
        var area = new TextArea("abcdefghij");
        var s = Create(Ui.VStack(area.With(a => a.Width = 300)));
        var f = area.Frame;
        var win = s.Window!;
        win.SendMouseDown(MouseButton.Left, f.Left + 12, f.Center.Y);
        win.SendMouseMove(f.Left + 60, f.Center.Y);
        win.SendMouseUp(MouseButton.Left, f.Left + 60, f.Center.Y);
        Assert.True(area.SelectedText.Length >= 3, $"expected a drag selection, got '{area.SelectedText}'");
    }

    [Fact]
    public void TextArea_Copy_Cut_Paste_With_Clipboard()
    {
        var area = new TextArea("alpha beta");
        var s = Create(Ui.VStack(area));
        s.Click(area.Frame.Center.X, area.Frame.Center.Y);
        s.KeyPress(Key.A, KeyModifiers.Control);       // select all
        s.KeyPress(Key.C, KeyModifiers.Control);       // copy
        Assert.Equal("alpha beta", s.App.Clipboard.GetText());
        s.KeyPress(Key.End);
        s.KeyPress(Key.V, KeyModifiers.Control);       // paste at the end
        Assert.Equal("alpha betaalpha beta", area.Text);
        s.KeyPress(Key.A, KeyModifiers.Control);
        s.KeyPress(Key.X, KeyModifiers.Control);       // cut
        Assert.Equal("", area.Text);
        Assert.Equal("alpha betaalpha beta", s.App.Clipboard.GetText());
    }

    [Fact]
    public void TextArea_Paste_Keeps_Newlines()
    {
        var area = new TextArea();
        var s = Create(Ui.VStack(area));
        s.Click(area.Frame.Center.X, area.Frame.Center.Y);
        s.App.Clipboard.SetText("one\ntwo");
        s.KeyPress(Key.V, KeyModifiers.Control);
        Assert.Equal("one\ntwo", area.Text);
        Assert.Equal(2, area.Text.Split('\n').Length);
    }

    [Fact]
    public void TextArea_Selection_Replaced_By_Typing()
    {
        var area = new TextArea("keep this");
        var s = Create(Ui.VStack(area));
        s.Click(area.Frame.Center.X, area.Frame.Center.Y);
        s.KeyPress(Key.A, KeyModifiers.Control);
        s.Type("replaced");
        Assert.Equal("replaced", area.Text);
    }

    [Fact]
    public void TextArea_Ctrl_Arrows_Jump_Words_And_Shift_Selects()
    {
        var area = new TextArea("alpha beta");
        var s = Create(Ui.VStack(area));
        s.Click(area.Frame.Center.X, area.Frame.Center.Y);
        s.KeyPress(Key.Home);
        s.KeyPress(Key.Right, KeyModifiers.Control);   // caret lands after "alpha"
        s.KeyPress(Key.Left, KeyModifiers.Control | KeyModifiers.Shift); // select "alpha" backwards
        Assert.Equal("alpha", area.SelectedText);
    }

    // ── ListBox v2 ───────────────────────────────────────────────────────────

    [Fact]
    public void ListBox_MultiSelect_Ctrl_Click_Toggles()
    {
        var listBox = new ListBox(new object?[] { "A", "B", "C", "D" }) { SelectionMode = ListBoxSelectionMode.Multiple };
        var s = Create(Ui.VStack(listBox));
        var f = listBox.Frame;
        var win = s.Window!;
        var rowY = (int i) => f.Top + 4 + i * 28 + 14;
        win.SendMouseDown(MouseButton.Left, f.Center.X, rowY(0));
        win.SendMouseUp(MouseButton.Left, f.Center.X, rowY(0));
        win.SendMouseDown(MouseButton.Left, f.Center.X, rowY(2), KeyModifiers.Control);
        win.SendMouseUp(MouseButton.Left, f.Center.X, rowY(2), KeyModifiers.Control);
        s.RunFrames();
        Assert.Equal([0, 2], listBox.SelectedIndices);
        win.SendMouseDown(MouseButton.Left, f.Center.X, rowY(2), KeyModifiers.Control); // toggle off
        win.SendMouseUp(MouseButton.Left, f.Center.X, rowY(2), KeyModifiers.Control);
        Assert.Equal([0], listBox.SelectedIndices);
    }

    [Fact]
    public void ListBox_MultiSelect_Shift_Click_Range()
    {
        var listBox = new ListBox(new object?[] { "A", "B", "C", "D", "E" }) { SelectionMode = ListBoxSelectionMode.Multiple };
        var s = Create(Ui.VStack(listBox));
        var f = listBox.Frame;
        var win = s.Window!;
        var rowY = (int i) => f.Top + 4 + i * 28 + 14;
        win.SendMouseDown(MouseButton.Left, f.Center.X, rowY(1));
        win.SendMouseUp(MouseButton.Left, f.Center.X, rowY(1));
        win.SendMouseDown(MouseButton.Left, f.Center.X, rowY(3), KeyModifiers.Shift);
        win.SendMouseUp(MouseButton.Left, f.Center.X, rowY(3), KeyModifiers.Shift);
        Assert.Equal([1, 2, 3], listBox.SelectedIndices);
    }

    [Fact]
    public void ListBox_MultiSelect_CtrlA_Selects_All()
    {
        var listBox = new ListBox(new object?[] { "A", "B", "C" }) { SelectionMode = ListBoxSelectionMode.Multiple };
        var s = Create(Ui.VStack(listBox));
        s.App.Windows[0].Focus(listBox);
        s.KeyPress(Key.A, KeyModifiers.Control);
        Assert.Equal([0, 1, 2], listBox.SelectedIndices);
        s.KeyPress(Key.Down, KeyModifiers.Shift);
        Assert.Equal([0, 1, 2], listBox.SelectedIndices); // end of list, range unchanged
        s.KeyPress(Key.Up, KeyModifiers.Shift);
        Assert.Equal([0, 1], listBox.SelectedIndices);    // range shrinks from the anchor
    }

    [Fact]
    public void ListBox_SingleMode_Ignores_Multi()
    {
        var listBox = new ListBox(new object?[] { "A", "B", "C" });
        var s = Create(Ui.VStack(listBox));
        var f = listBox.Frame;
        var win = s.Window!;
        var rowY = (int i) => f.Top + 4 + i * 28 + 14;
        win.SendMouseDown(MouseButton.Left, f.Center.X, rowY(0));
        win.SendMouseUp(MouseButton.Left, f.Center.X, rowY(0));
        win.SendMouseDown(MouseButton.Left, f.Center.X, rowY(2), KeyModifiers.Control);
        win.SendMouseUp(MouseButton.Left, f.Center.X, rowY(2), KeyModifiers.Control);
        Assert.Equal(2, listBox.SelectedIndex);
        Assert.Equal([2], listBox.SelectedIndices); // single mode: one selection only
    }

    [Fact]
    public void ListBox_Virtualization_Handles_Very_Large_Lists()
    {
        // 200,000 items: layout must stay O(visible) via the width sample limit.
        var items = Enumerable.Range(0, 200_000).Select(i => (object?)$"item {i}").ToArray();
        var listBox = new ListBox(items) { RowHeight = 24, WidthSampleLimit = 100 };
        var s = Create(Ui.VStack(listBox.With(l => l.Height = 240)));
        s.RunFrames();
        Assert.True(listBox.DesiredSize.Height >= 240);
        // Scroll near the end via keyboard and select it.
        s.App.Windows[0].Focus(listBox);
        s.KeyPress(Key.End);
        Assert.Equal(199_999, listBox.SelectedIndex);
        Assert.Equal("item 199999", listBox.SelectedItem?.ToString());
        // Render a frame — only the last rows are touched.
        s.RunFrames();
        var png = s.SnapshotPng();
        Assert.True(png.Length > 500);
    }

    [Fact]
    public void ListBox_SetSelectedIndices_Programmatic()
    {
        var listBox = new ListBox(new object?[] { "A", "B", "C", "D" }) { SelectionMode = ListBoxSelectionMode.Multiple };
        var s = Create(Ui.VStack(listBox));
        listBox.SetSelectedIndices([1, 3]);
        Assert.Equal([1, 3], listBox.SelectedIndices);
        Assert.Equal("B", listBox.SelectedItems[0]?.ToString());
        Assert.Equal("D", listBox.SelectedItems[1]?.ToString());
        listBox.ClearSelection();
        Assert.Equal([], listBox.SelectedIndices);
        Assert.Equal(-1, listBox.SelectedIndex);
    }

    [Fact]
    public void ListBox_ItemsChanged_Prunes_Out_Of_Range_Selection()
    {
        var listBox = new ListBox(new object?[] { "A", "B", "C" }) { SelectionMode = ListBoxSelectionMode.Multiple };
        var s = Create(Ui.VStack(listBox));
        listBox.SetSelectedIndices([0, 2]);
        listBox.Items = new object?[] { "A" }; // shrink collection
        Assert.Equal([0], listBox.SelectedIndices);
        Assert.Equal(0, listBox.SelectedIndex);
    }
}
