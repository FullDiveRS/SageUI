using SageUI;
using SageUI.Software.Hardware;

namespace SageUI.Samples.HardwareDemo;

/// <summary>
/// Hardware access demo: direct access to the graphics, audio and input devices behind the UI.
/// Run: dotnet run --project samples/SageUI.Samples.HardwareDemo
/// Screenshot: dotnet run --project samples/SageUI.Samples.HardwareDemo -- --screenshot hardware.png
/// </summary>
public static class Program
{
    static Label _report = null!;
    static Label _status = null!;
    static App _app = null!;

    public static int Main(string[] args)
    {
        var builder = App.Create("SageUI Hardware Demo")
            .OnReady(_ => { })
            .Theme(Theme.Dark())
            .Window(w => w
                .Title("SageUI Hardware Access")
                .Size(680, 430)
                .MinSize(560, 380)
                .Content(BuildRoot()));

        return SageUI.Headless.HeadlessRunner.RunOrScreenshot(builder, args, frames: 20);
    }

    static Widget BuildRoot()
    {
        var root = Ui.VStack(12,
            Ui.H1("Hardware access"),
            Ui.Muted("Direct access to the graphics, audio and input devices — SDL-backed, graceful without hardware."),
            Ui.Separator(),
            _report = Ui.Muted(Report()).With(l => l.Wrap = true).With(l => l.Height = 92),
            Ui.HStack(
                Ui.Button("Refresh").OnClick(() =>
                {
                    _report.Text = Report();
                    _status.Text = "Hardware report refreshed.";
                }),
                Ui.Button("Beep 440 Hz").OnClick(() =>
                {
                    try
                    {
                        Hardware.Audio.Beep(440, 300, wait: false);
                        _status.Text = "Audio: 440 Hz tone queued on the playback device.";
                    }
                    catch (Exception ex) { _status.Text = $"Audio unavailable: {ex.Message}"; }
                }),
                Ui.Button("Beep 880 Hz").OnClick(() =>
                {
                    try
                    {
                        Hardware.Audio.Beep(880, 200, wait: false);
                        _status.Text = "Audio: 880 Hz tone queued.";
                    }
                    catch (Exception ex) { _status.Text = $"Audio unavailable: {ex.Message}"; }
                }),
                Ui.Button("Poll input").OnClick(() =>
                {
                    try
                    {
                        Hardware.Input.Poll();
                        _status.Text = $"Input: {Hardware.Input.Keyboard.PressedCount} key(s) held, " +
                            $"mouse at {Hardware.Input.Mouse.Position.X}×{Hardware.Input.Mouse.Position.Y}, " +
                            $"{Hardware.Input.Controllers.Count} game controller(s).";
                    }
                    catch (Exception ex) { _status.Text = $"Input unavailable: {ex.Message}"; }
                })),
            Ui.Separator(),
            Ui.H2("Graphics devices"),
            Ui.Muted(DeviceList()).With(l => l.Wrap = true).With(l => l.Height = 64),
            _status = Ui.Muted("Ready.").With(l => l.Wrap = true).With(l => l.Height = 44));
        return root.Padding(16);
    }

    static string Report()
    {
        try
        {
            Hardware.Initialize(HardwareSubsystems.All);
            return Hardware.Describe();
        }
        catch (Exception ex)
        {
            return $"Hardware layer unavailable: {ex.Message}";
        }
    }

    static string DeviceList()
    {
        try
        {
            var displays = Hardware.Graphics.EnumerateDisplays();
            var gpu = Hardware.Graphics.QueryGpu();
            var lines = displays.Select(d =>
                $"• {d.Name}: {d.Bounds.Width}×{d.Bounds.Height} @ {(int)d.Dpi} dpi{(d.IsPrimary ? " (primary)" : "")}");
            if (gpu != null)
                lines = lines.Append($"• GPU: {gpu.Renderer} — {gpu.Version} (vendor: {gpu.Vendor}){(gpu.IsSoftware ? " — software rasterizer" : "")}");
            var result = string.Join("\n", lines);
            return result.Length == 0 ? "No display server detected (headless)." : result;
        }
        catch (Exception ex)
        {
            return $"Device enumeration unavailable: {ex.Message}";
        }
    }
}
