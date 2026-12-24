# The SageUI.Software library (software rendering)

`SageUI.Software` packages SageUI's **software rendering stack** as a standalone library: pure-CPU rasterization with no GPU, no windowing system and no display required. It exists for everything that needs *SageUI pixels* without *SageUI windows*:

- **One-call widget → PNG** for documentation, READMEs, CI artifacts, thumbnails, e-mail embeds.
- **Server-side / headless image generation** (reports, badges, previews).
- **Embedding**: feed SageUI frames into any host that owns a surface (video encoders, remote-desktop pipelines, e-paper, embedded panels).
- **GPU-less environments** where the SDL3 or GL stack isn't available.

## Packages

| Package | Role |
| --- | --- |
| `SageUI.Core` | Widgets, layouts, bindings — no rendering code. |
| **`SageUI.Software`** | **Software rendering library: `SoftwareRenderer`, `SoftwareRenderTarget`, `SoftwarePlatform`, `UiSnapshot`.** |
| `SageUI.Skia` | Shared Skia plumbing (fonts, text, GPU renderer). |
| `SageUI.Sdl` | Real desktop windows (CPU-presented or GPU via OpenGL). |
| `SageUI.Headless` | Test harness on top of software rendering (virtual clock, input simulation). |
| `SageUI` | Umbrella referencing all of the above. |

## One-call snapshots

```csharp
using SageUI;
using SageUI.Software;

byte[] png = UiSnapshot.RenderToPng(
    Ui.VStack(10, Ui.H1("Weekly report"), Ui.ProgressBar(0.68)),
    new Size(480, 240),
    theme: Theme.Light());

string path = UiSnapshot.SavePng(content, new Size(480, 240), "out/preview.png");

SageUI.IImage img = UiSnapshot.Render(content, new Size(480, 240));  // in-memory
```

`RenderToPng` builds a transient off-screen app, attaches the widget tree, lays out, renders one frame and encodes — no window, no event loop, no display. The widget is attached to that ephemeral window, so `OnAttached` hooks and image loading behave exactly like on screen.

## The pieces

- **`SoftwareRenderer : IRenderer`** — pure-CPU raster through Skia's raster backend. Also exposes `BeginBitmapFrame(SKBitmap)` so embedders can draw into bitmaps they own.
- **`SoftwareRenderTarget : IRenderTarget`** — owns a bitmap, renders frames into it, `Snapshot()` / `EncodePng()` for capture, `Resize()` for size changes. Requires a `SoftwareRenderer` (frames must land in the target's own bitmap).
- **`SoftwarePlatform : IPlatformBackend`** — windowless platform: windows are bitmap targets, the run loop ends on `Quit()`, clipboard is in-memory.
- **`UiSnapshot`** — the static facade shown above.

## Using the software backend for an app

```csharp
App.Create("Tool")
   .Software()                 // = SoftwarePlatform + SoftwareRenderer (off-screen)
   .Window(w => w.Size(640, 480).Content(BuildUi()))
   .OnReady(a => File.WriteAllBytes("ui.png", ((SoftwareWindow)a.Windows[0].Backend).CapturePng()))
   .Build();
```

`.Software()` is one of the four backend choices on `AppBuilder` — `.Sdl()` (desktop windows), `.Gpu()` (GPU-accelerated), `.Headless()` (tests), `.Software()` (windowless rendering).

## Hardware access in the same package

Since v0.3 the same package also carries `SageUI.Software.Hardware` — direct access to the graphics, audio and input devices (`Hardware.Audio.Beep(...)`, `Hardware.Graphics.QueryGpu()`, `Hardware.Input.Poll()`, …). See `docs/HardwareAccess.md`.

## How it fits with the GPU path

Software and GPU rendering share the identical widget/`ICanvas` code; only the last stage differs (CPU raster into a bitmap vs GPU raster into an OpenGL framebuffer). Pixel output is theme-identical — the verification captures for both backends show the same colors. Choose software when you need determinism or have no GPU; choose GPU for smooth scaled presentation with vsync on desktops.
