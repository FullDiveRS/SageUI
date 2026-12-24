namespace SageUI.Samples.Minimal;

/// <summary>
/// The smallest SageUI application: a window, a heading, a label and a button.
/// Run: dotnet run --project samples/SageUI.Samples.Minimal
/// Screenshot: dotnet run --project samples/SageUI.Samples.Minimal -- --screenshot minimal.png
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        var clicks = 0;
        var counter = new Label("You have not clicked yet.") { IsMuted = true };
        App app = null!;

        var builder = App.Create("SageUI Minimal")
            .OnReady(a => app = a)
            .Window(w => w
                .Title("Hello SageUI")
                .Size(420, 240)
                .Content(
                    Ui.VStack(16,
                        Ui.H1("Hello, SageUI!"),
                        Ui.Muted("A fluent, cross-platform UI framework for .NET 8 — rendered with Skia."),
                        counter,
                        Ui.Separator(),
                        Ui.HStack(
                            Ui.Button("Click me").Primary().OnClick(() =>
                            {
                                clicks++;
                                counter.Text = clicks == 1
                                    ? "You clicked once. Nice."
                                    : $"You clicked {clicks} times.";
                            }),
                            Ui.Spacer(),
                            Ui.Button("Quit").OnClick(() => app.Quit())
                        ))
                    .Padding(20)));

        return SageUI.Headless.HeadlessRunner.RunOrScreenshot(builder, args, frames: 5);
    }
}
