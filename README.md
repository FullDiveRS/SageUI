## This Project was created by GLM 5.3-FLASH, you may use it, study it or fork it as long as it retains the MIT License

# SageUI

**A fluent, cross-platform UI framework for .NET 8.** Write desktop applications for Windows, macOS and Linux in a few lines of C# — rendered with Skia, windowed by **SageUI's own native X11 backend on Linux** (no SDL needed), SDL3 on Windows/macOS, and fully testable headless.

```csharp
App.Create("Hello")
   .Window(w => w
       .Title("Hello SageUI")
       .Size(420, 240)
       .Content(
           Ui.VStack(16,
               Ui.H1("Hello, SageUI!"),
               Ui.Muted("A fluent UI framework for .NET."),
               Ui.Button("Click me").Primary().OnClick(() => Console.WriteLine("clicked!")))
           .Padding(20)))
   .Run();
```

> SageUI answers one question: *how fast can a C# developer go from an empty folder to a working, good-looking desktop app?* One NuGet package, no XAML, no designers, no markup — just readable, chainable C#.

---

## Why SageUI

- **Fluent builder API** — `Ui.VStack(...)`, `Ui.Button("Save").Primary().OnClick(Save)`: the whole UI reads like the screen it describes.
- **Cross-platform** — one codebase, real native windows on Linux through SageUI's own X11 backend and on Windows/macOS through SDL3, rendered identically everywhere (Skia).
- **GPU or software rendering** — `.Gpu()` renders through Skia's OpenGL backend with vsync; the `SageUI.Software` library renders pure-CPU with zero display dependencies (one-call widget→PNG snapshots included).
- **Hardware access** — direct access to the graphics, audio and input devices behind the UI: display/GPU enumeration, PCM playback and capture, raw keyboard/mouse polling and game controllers with rumble. SDL-backed, dynamic loading, graceful without hardware.
- **Zero markup** — no XAML, no storyboards. Everything is plain C#, so it diffs, reviews and refactors like ordinary code.
- **Built-in MVVM** — `box.BindText(vm, v => v.Name, twoWay: true)`; `ObservableCollection<T>` support; no external MVVM framework needed.
- **Testable by design** — the headless backend renders off-screen with a virtual clock; drive clicks, typing and dialogs deterministically in plain xunit tests, and export PNG screenshots.
- **Complete widget set** — menus, dialogs, toasts, tooltips, lists, combo boxes, sliders, text fields (with selection + clipboard), progress bars, scroll containers and more.

## Quick start

**Prerequisites:** [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
On Linux the native SDL3 library is required for real windows (nothing to install — libX11 is part of every desktop; GPU windows use GLX via libGL); without a display or the library, apps automatically fall back to the headless backend.

**Build and run the samples:**

```bash
dotnet build SageUI.sln
dotnet run --project samples/SageUI.Samples.Minimal    # smallest app
dotnet run --project samples/SageUI.Samples.Gallery    # every widget in one window
dotnet run --project samples/SageUI.Samples.Contacts   # full MVVM app (add/edit/delete contacts)
```

**Capture screenshots** (headless, works without a display):

```bash
dotnet run --project samples/SageUI.Samples.Gallery -- --screenshot gallery.png
```

**Reference from your own project:**

```bash
dotnet add package SageUI            # umbrella: core + Skia renderer + SDL backend + headless
```

## The 60-second tour

```csharp
var vm = new OrderViewModel();                       // implements INotifyPropertyChanged

App.Create("Order Manager")
   .Theme(Theme.Dark())                              // or Theme.Light(), Theme.Ocean(), your own
   .Window(w => w
       .Title("Orders")
       .Size(900, 600)
       .Content(
           Ui.VStack(8,
               // menu bar with dropdowns
               new MenuBar().Add(new Menu("File")
                   .AddItem("New", _ => NewOrder())
                   .AddItem("Exit", _ => app.Quit())),

               // two-way bound search box + list
               Ui.TextField().Placeholder("Search…").Flex(1),
               new ListBox().Height(200),

               // buttons with enablement bound to the view model
               Ui.HStack(
                   Ui.Button("Save").Primary().OnClick(Save),
                   Ui.Button("Delete").Danger().OnClick(Delete))))
       .OnReady(w =>
       {
           w.Content!.Find("searchBox")!.BindText(vm, v => v.Filter, twoWay: true);
       }))
   .Run();
```

Full working code lives in `samples/SageUI.Samples.Contacts/Program.cs`.

## What's in the box

| Area | Widgets / services |
| --- | --- |
| **Layout** | `StackPanel` (`Ui.VStack`/`Ui.HStack`), `Grid` (`"55%"`, `"Auto"`, `"*"`, `"2*"` columns), `DockPanel`, `Panel` (absolute + aligned), `ScrollViewer`, `Separator`, `Spacer` (flex) |
| **Controls** | `Label`, `Button`, `CheckBox`, `Switch`, `Slider`, `ProgressBar` (incl. indeterminate), `TextBox` (selection, clipboard, passwords), `TextArea`, `ComboBox`, `ListBox`, `Image`, `MenuBar`, `StatusBar` |
| **Overlays** | Modal dialogs (`Dialogs.MessageBox/Confirm/Prompt`), dropdown popups, toasts, hover tooltips |
| **MVVM** | `BindText`, `BindChecked`, `BindValue`, `BindEnabled`, `BindVisible`, `BindItems`, `BindSelection` — all change-notification aware |
| **Themes** | `Theme.Dark()`, `Theme.Light()`, `Theme.Ocean()` + fully customizable palette, fonts and metrics |
| **Backends** | `SdlPlatform` (real windows), `HeadlessPlatform` (off-screen, virtual clock), auto-detection |
| **Apps** | Timers, dispatch queue, clipboard, focus management, multi-window, `App.Frame()` for manual stepping |

## Documentation

| Document | Contents |
| --- | --- |
| [docs/GettingStarted.md](docs/GettingStarted.md) | First app in 5 minutes, project setup, platform selection |
| [docs/Layout.md](docs/Layout.md) | Stacks, grids, docking, alignment, flex, scrolling |
| [docs/Widgets.md](docs/Widgets.md) | Every control with code samples |
| [docs/DataBinding.md](docs/DataBinding.md) | MVVM patterns, two-way bindings, observable collections |
| [docs/Theming.md](docs/Theming.md) | Themes, palettes, custom design tokens |
| [docs/DialogsAndMenus.md](docs/DialogsAndMenus.md) | Modal dialogs, popups, menus, toasts, tooltips |
| [docs/HeadlessTesting.md](docs/HeadlessTesting.md) | Deterministic UI tests and screenshot capture |
| [docs/PlatformBackends.md](docs/PlatformBackends.md) | Native X11 / SDL3 / headless backends, writing a custom backend |
| [docs/Packaging.md](docs/Packaging.md) | NuGet packaging and publishing apps |
| [ARCHITECTURE.md](ARCHITECTURE.md) | How the framework is designed inside |

## Testing your UI

```csharp
[Fact]
public void Save_button_saves_the_order()
{
    using var session = HeadlessTestSession.CreateFromContent(
        Ui.VStack(orderView, Ui.Button("Save").Primary().Name("save")));

    session.Click(orderView.Frame.Center.X, orderView.Frame.Center.Y);
    session.KeyPress(Key.Enter);                       // confirm the modal dialog
    Assert.True(vm.Saved);
}
```

No displays, no flaky waits — input simulation and a virtual clock make UI tests deterministic. See [docs/HeadlessTesting.md](docs/HeadlessTesting.md).

## Project layout

```
SageUI/
├── src/
│   ├── SageUI.Core/       # widgets, layouts, themes, bindings, dialogs (no rendering deps)
│   ├── SageUI.Skia/       # SkiaSharp renderer, fonts, text, images
│   ├── SageUI.X11/        # SageUI's own native X11 backend (real windows, no SDL)
│   ├── SageUI.Sdl/        # SDL3 desktop backend (Windows/macOS alternative)
│   ├── SageUI.Headless/   # deterministic off-screen backend + test harness
│   └── SageUI/            # umbrella package (references all of the above)
├── samples/               # Minimal, Gallery, Contacts (MVVM)
├── tests/SageUI.Tests/    # xunit suite (layout, interactions, bindings, rendering)
└── docs/                  # per-topic guides
```

## Status & roadmap

SageUI is **v0.5.0** — a complete, working foundation. Highlights: **SageUI's own native X11 windowing (v0.5)** — real Linux windows through Xlib + GLX with zero third-party dependencies (GPU rendering via GLX, software rendering via XPutImage, X11-selection clipboard); full TextArea editing (selection, clipboard), virtualized multi-select ListBox, GPU-accelerated rendering (`.Gpu()`), the SageUI.Software rendering library, the hardware access layer (graphics/audio/input devices), and SDL3 windowing for Windows/macOS (v0.4, verified against SDL 3.4.20). Known limitations, planned for later versions:

- No window DPI scaling yet (coordinates are client pixels).
- No data-grid / tree-view widget yet.
- GPU path rasterizes widgets through Skia's GL backend; a fully GPU-resident (texture-atlas) widget renderer is a future direction.

Contributions welcome — the backend interfaces (`IPlatformBackend`, `IRenderer`) are documented in [docs/PlatformBackends.md](docs/PlatformBackends.md).

## License

MIT — see [LICENSE](LICENSE).
