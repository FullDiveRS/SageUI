using SageUI.Software.Hardware;

namespace SageUI.Samples.Gallery;

/// <summary>
/// Widget gallery: shows the whole control set, theme switching, dialogs, toasts and menus.
/// Run: dotnet run --project samples/SageUI.Samples.Gallery
/// Screenshot: dotnet run --project samples/SageUI.Samples.Gallery -- --screenshot gallery.png
/// </summary>
public static class Program
{
    static readonly List<object?> LogEntries = [];
    static ListBox _log = new();
    static readonly List<object?> _multiSelectItems =
        Enumerable.Range(1, 40).Select(i => (object?)$"Selectable row {i}").ToList();
    static App _app = null!;
    static int _themeIndex;
    static Label _hardwareReport = null!;

    public static int Main(string[] args)
    {
        _log = new ListBox { RowHeight = 24 };
        Log("Gallery starting…");
        // Hardware access layer (v0.3): direct graphics/audio/input devices via SDL.
        Hardware.Initialize(HardwareSubsystems.All);

        var builder = App.Create("SageUI Gallery")
            .OnReady(a =>
            {
                _app = a;
                Log("Every widget in one window — use the menus above");
            })
            .Theme(Theme.Dark())
            .Window(w => w
                .Title("SageUI Widget Gallery")
                .Size(960, 640)
                .MinSize(640, 480)
                .Content(BuildRoot()));

        return SageUI.Headless.HeadlessRunner.RunOrScreenshot(builder, args, frames: 45);
    }

    static Widget BuildHardwarePanel()
    {
        _hardwareReport = Ui.Muted("Initializing hardware…").With(l => l.Wrap = true).With(l => l.Height = 88);
        return Ui.VStack(6,
            _hardwareReport,
            Ui.HStack(
                Ui.Button("Refresh").OnClick(RefreshHardware),
                Ui.Button("Beep 440 Hz").OnClick(() =>
                {
                    try { Hardware.Audio.Beep(440, 250, wait: false); Log("Audio: tone queued on the playback device"); }
                    catch (Exception ex) { Log($"Audio unavailable: {ex.Message}"); }
                }),
                Ui.Button("Poll input").OnClick(() =>
                {
                    try
                    {
                        Hardware.Input.Poll();
                        Log($"Input: {Hardware.Input.Keyboard.PressedCount} key(s) held, mouse at {Hardware.Input.Mouse.Position.X}×{Hardware.Input.Mouse.Position.Y}, {Hardware.Input.Controllers.Count} controller(s)");
                    }
                    catch (Exception ex) { Log($"Input unavailable: {ex.Message}"); }
                })));
    }

    static void RefreshHardware()
    {
        try
        {
            Hardware.Initialize(HardwareSubsystems.All);
            _hardwareReport.Text = SageUI.Software.Hardware.Hardware.Describe();
            Log("Hardware report refreshed");
        }
        catch (Exception ex)
        {
            _hardwareReport.Text = $"Hardware unavailable: {ex.Message}";
        }
    }

    static Widget BuildRoot()
    {
        var menuBar = new MenuBar()
            .Add(new Menu("File")
                .AddItem("New Window", _ => Log("File → New Window (not implemented in sample)"))
                .Add(MenuItem.Separator())
                .AddItem("Exit", _ => _app.Quit()))
            .Add(new Menu("Dialogs")
                .AddItem("Message box…", _ => ShowMessageBox())
                .AddItem("Confirm…", _ => ShowConfirm())
                .AddItem("Prompt…", _ => ShowPrompt()))
            .Add(new Menu("Help")
                .AddItem("About SageUI", _ => ShowMessageBox()));

        var content = new DockPanel()
            .Add(menuBar.With(m => m.Dock = Dock.Top))
            .Add(BuildBody());

        var statusBar = new StatusBar();
        statusBar.AddLeft("Ready");
        statusBar.AddRight($"SageUI 0.5.0 • Skia renderer • {UiServices.App?.Platform.Name ?? "no platform"} + hardware access");

        return new Panel(new DockPanel()
            .Add(statusBar.With(s => s.Dock = Dock.Bottom))
            .Add(content));
    }

    static Widget BuildBody()
    {
        var header = Ui.HStack(
            Ui.H1("Widget Gallery"),
            Ui.Spacer(),
            Ui.Muted("Fluent • Cross-platform • Skia")).Margin(16, 14);

        var leftColumn = Ui.VStack(10,
            Ui.H2("Text"),
            new Label("Body label — long text wraps onto multiple lines when Wrap is enabled, like this sentence demonstrates nicely.").Wrap(),
            Ui.Muted("Muted label"),
            new Label("Small caption") { FontSize = 12 },
            Ui.Separator(),
            Ui.H2("Inputs"),
            new TextBox("Hello SageUI").Placeholder("Type here…").Tooltip("Single-line text field"),
            new TextBox("hunter2").Password(),
            new TextArea("Multi-line text area.\nLine two.\nLines wrap when they exceed the control width."),
            Ui.HStack(10,
                Ui.TextField().Placeholder("Search…").Flex(1),
                Ui.Button("Search").OnClick(() => Log("Search clicked"))),
            Ui.HStack(20,
                Ui.CheckBox("Checkbox", isChecked: true),
                Ui.Switch(isChecked: false).Tooltip("A switch"),
                Ui.ComboBox("Alpha", "Beta", "Gamma", "Delta").Width(140)));

        var rightColumn = Ui.VStack(10,
            Ui.H2("Sliders & progress"),
            Ui.HStack(12,
                Ui.Muted("Volume").Width(52).AlignV(VerticalAlignment.Center),
                Ui.Slider(0, 100, 42).Flex(1),
                Ui.Muted("42")),
            Ui.ProgressBar(0.7),
            Ui.ProgressBar().Indeterminate().Width(220),
            Ui.Separator(),
            Ui.H2("Buttons"),
            Ui.HStack(10,
                Ui.Button("Default").OnClick(() => Log("Default clicked")),
                Ui.Button("Primary").Primary().OnClick(() => Log("Primary clicked")),
                Ui.Button("Danger").Danger().OnClick(() => Log("Danger clicked"))),
            Ui.HStack(10,
                Ui.Button("Toast").OnClick(ShowToast),
                Ui.Button("Theme ▸").OnClick(CycleTheme)),
            Ui.Separator(),
            Ui.H2("List"),
            _log.With(l => l.Height = 140),
            Ui.Muted("Double-click a row to activate it"),
            Ui.Separator(),
            Ui.H2("Multi-select list"),
            new ListBox(_multiSelectItems) { RowHeight = 24, SelectionMode = ListBoxSelectionMode.Multiple }
                .With(l => l.Height = 110)
                .OnSelect((_, _) => { }),
            Ui.Muted("Ctrl+click toggles · Shift+click ranges · Ctrl+A selects all"),
            Ui.Separator(),
            Ui.H2("Hardware"),
            BuildHardwarePanel());

        var grid = new Grid().Columns("55%", "45%").Rows("*")
            .Add(leftColumn.Cell(0, 0), 0, 0)
            .Add(rightColumn.Cell(1, 0), 1, 0);

        return Ui.VStack(
            header,
            new ScrollViewer(grid).Flex(1));
    }

    static void CycleTheme()
    {
        _themeIndex = (_themeIndex + 1) % 3;
        _app.Theme = _themeIndex switch { 1 => Theme.Light(), 2 => Theme.Ocean(), _ => Theme.Dark() };
        foreach (var w in _app.Windows) w.InvalidateRender();
        Log($"Theme switched (index {_themeIndex})");
    }

    static void ShowMessageBox()
    {
        Log("Dialog: message box opened");
        _ = Dialogs.ShowMessage(_app.Windows[0], "About SageUI",
            "SageUI is a fluent C# UI framework rendered with Skia and windowed with SDL3.\n\nThis modal dialog blocks input to the window behind it.");
    }

    static void ShowConfirm()
    {
        _ = Dialogs.Confirm(_app.Windows[0], "Confirm", "Delete the selected item? This cannot be undone.",
                okText: "Delete", danger: true)
            .ContinueWith(t => Log(t.Result ? "Dialog: confirmed delete" : "Dialog: cancelled"), TaskScheduler.Default);
    }

    static void ShowPrompt()
    {
        _ = Dialogs.Prompt(_app.Windows[0], "Your name", "What should we call you?", "Ada")
            .ContinueWith(t => Log($"Dialog: prompt returned '{t.Result ?? "(cancelled)"}'"), TaskScheduler.Default);
    }

    static void ShowToast()
    {
        _app.Windows[0].Overlays.ShowToast("Everything saved successfully.", ToastSeverity.Success);
        Log("Toast shown");
    }

    static void Log(string message)
    {
        var time = DateTime.Now.ToString("HH:mm:ss");
        LogEntries.Insert(0, $"{time}  {message}");
        if (LogEntries.Count > 200) LogEntries.RemoveAt(LogEntries.Count - 1);
        _log.Items = LogEntries.ToList();
    }
}
