using SageUI;
using SageUI.Headless;

namespace SageUI.Tests;

public class AppAndTextTests : IDisposable
{
    HeadlessSession? _session;

    public void Dispose() => _session?.Dispose();

    HeadlessSession Create(Widget? content = null)
    {
        _session?.Dispose();
        _session = HeadlessTestSession.CreateFromContent(content ?? Ui.Panel());
        return _session;
    }

    [Fact]
    public void Timer_Fires_After_Virtual_Time()
    {
        var s = Create();
        var ticks = 0;
        var timer = s.App.Every(TimeSpan.FromMilliseconds(100), () => ticks++);
        // Virtual time advances in steps; each 100 ms elapsed fires exactly one tick.
        s.AdvanceTime(100, frames: 1);
        s.AdvanceTime(100, frames: 1);
        s.AdvanceTime(50, frames: 1);
        Assert.Equal(2, ticks);
        timer.Cancel();
        s.AdvanceTime(500, frames: 3);
        Assert.Equal(2, ticks); // no more ticks after cancel
    }

    [Fact]
    public void Invoke_Runs_On_Next_Frame()
    {
        var s = Create();
        var ran = false;
        s.App.Invoke(() => ran = true);
        Assert.False(ran);
        s.RunFrames();
        Assert.True(ran);
    }

    [Fact]
    public void InvokeLater_Runs_After_Delay()
    {
        var s = Create();
        var ran = false;
        s.App.InvokeLater(() => ran = true, TimeSpan.FromMilliseconds(200));
        s.RunFrames(2);
        Assert.False(ran);
        s.AdvanceTime(300, frames: 3);
        Assert.True(ran);
    }

    [Fact]
    public void Closing_Last_Window_Removes_It_From_App()
    {
        var s = Create();
        var window = s.App.Windows[0];
        window.Close();
        Assert.Empty(s.App.Windows);
        Assert.True(window.IsClosed);
    }

    [Fact]
    public void Clipboard_RoundTrips()
    {
        var s = Create();
        s.App.Clipboard.SetText("hello");
        Assert.Equal("hello", s.App.Clipboard.GetText());
        Assert.True(s.App.Clipboard.HasText);
    }

    [Fact]
    public void Widget_Find_Locates_Named_Descendant()
    {
        var s = Create(Ui.VStack(
            Ui.Panel(Ui.Button("Deep").Name("deep-button"))));
        Assert.NotNull(s.Content!.Find("deep-button"));
        Assert.Null(s.Content!.Find("missing"));
    }

    [Fact]
    public void TextLayout_Wraps_At_Word_Boundaries()
    {
        using var renderer = new SageUI.Skia.SkiaRenderer();
        var metrics = renderer.TextMetrics!;
        var font = new Font(14);
        var lines = TextLayout.Wrap("one two three four", font, 100, metrics);
        Assert.True(lines.Count >= 2, "long text should wrap into multiple lines");
        var text = "one two three four";
        Assert.Equal(0, lines[0].Start);
        Assert.True(lines.All(l => l.Start + l.Length <= text.Length));
        Assert.True(lines.All(l => l.Length == 0 || text[l.Start] != ' '), "lines never start with a wrapped-away space");
    }

    [Fact]
    public void TextLayout_Honors_Explicit_Newlines()
    {
        using var renderer = new SageUI.Skia.SkiaRenderer();
        var lines = TextLayout.Wrap("a\nb\nc", new Font(14), double.PositiveInfinity, renderer.TextMetrics!);
        Assert.Equal(3, lines.Count);
    }

    [Fact]
    public void TextLayout_Position_Maps_RoundTrip()
    {
        using var renderer = new SageUI.Skia.SkiaRenderer();
        var lines = TextLayout.Wrap("hello world foo", new Font(14), 60, renderer.TextMetrics!);
        var (li, col) = TextLayout.PositionToLine(lines, 8);
        Assert.Equal(8, TextLayout.LineToPosition(lines, li, col));
    }

    [Fact]
    public void Theme_Presets_Differ_And_Clone_Deeply()
    {
        var dark = Theme.Dark();
        var light = Theme.Light();
        Assert.NotEqual(dark.Background, light.Background);
        var copy = dark.WithAccent(Color.Red);
        Assert.Equal(Color.Red, copy.Accent);
        Assert.NotEqual(Color.Red, dark.Accent);
    }
}
