# Getting started with SageUI

## Install

SageUI targets **.NET 8**. Create a console project and add the umbrella package (or reference the projects in this solution):

```bash
dotnet new console -n MyApp
cd MyApp
dotnet add package SageUI        # when published; in this repo use a project reference
```

Project reference for repo consumers:

```xml
<ItemGroup>
  <ProjectReference Include="path/to/SageUI/src/SageUI/SageUI.csproj" />
</ItemGroup>
```

## Your first window

```csharp
using SageUI;

App.Create("My First App")
   .Window(w => w
       .Title("Hello")
       .Size(480, 320)
       .Content(
           Ui.VStack(12,
               Ui.H1("Hello, SageUI!"),
               Ui.Muted("Edit Program.cs and the UI hot-reloads on the next build."),
               Ui.Button("Close").OnClick(() => app.Quit()))
           .Padding(16)))
   .Run();
```

`App.Create(...)` returns an `AppBuilder`. Every `.Window(...)` call registers a window that is created when the app builds; `.Run()` opens them and pumps the event loop until the last window closes (or `app.Quit()`).

### The builder surface

| Call | Purpose |
| --- | --- |
| `App.Create(name)` | Start a builder. |
| `.Theme(theme)` | Set the app-wide theme (default `Theme.Dark()`). |
| `.Window(w => w.Title(...).Size(...).Content(...))` | Register a window; call multiple times for several windows. |
| `.OnReady(app => ...)` | Runs after the app builds and windows exist — the right place for bindings. |
| `.Sdl()` / `.Gpu()` / `.Headless()` / `.Software()` | Force a backend: desktop windows, GPU-accelerated windows, tests, or windowless software rendering; default is auto-detection. |
| `Hardware.Initialize(...)` | Opt-in hardware access (graphics/audio/input devices) — see `docs/HardwareAccess.md`. |
| `.Run()` / `.Start()` | Build and run (blocks). |
| `.Build()` | Build without running (tests, custom loops). |

## Choosing a platform

| Situation | What happens |
| --- | --- |
| Windows / macOS / Linux with a display | **Native X11** backend on Linux opens real OS windows (no extra dependencies); SDL3 on Windows/macOS. |
| Linux without `DISPLAY`/`WAYLAND_DISPLAY` | **Headless** backend automatically (off-screen). |
| `SAGEUI_HEADLESS=1` env var | Forces headless. |
| SDL native library missing | Falls back to headless with no crash. |

Force either explicitly: `.Sdl()` or `.Headless()`.

## Timers, dispatch and clipboard

```csharp
app.Every(TimeSpan.FromSeconds(1), () => status.Text = $"up {seconds++}s");  // repeating timer
app.InvokeLater(() => Console.WriteLine("later"), TimeSpan.FromSeconds(2));  // delayed
app.Invoke(() => Console.WriteLine("next frame"));                           // next frame

app.Clipboard.SetText("copied!");        // platform clipboard
var text = app.Clipboard.GetText();
```

## Multiple windows

```csharp
var builder = App.Create("Multi")
    .Window(w => w.Title("Main").Content(mainView))
    .OnReady(app => app.Window(w => w.Title("Inspector").Size(300, 200).Content(inspectorView)));
builder.Run();
```

## Command-line screenshots

Every sample supports `--screenshot path.png`: the app renders headless for a fixed number of frames, saves a PNG, and exits. Wire the same helper into your own apps via `SageUI.Headless.HeadlessRunner.RunOrScreenshot(builder, args)`.

## Next steps

- [Layout](Layout.md) — arrange your widgets.
- [Widgets](Widgets.md) — the full control catalog.
- [DataBinding](DataBinding.md) — wire views to view models.
