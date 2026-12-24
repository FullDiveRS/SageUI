# SageUI architecture

## Goals

1. **A developer writing an app should think in widgets, not pixels.** The fluent API (`Ui.VStack`, `Ui.Button("Save").Primary()`) is the primary surface; everything below it is implementation detail.
2. **One UI definition, three execution modes.** The same widget tree runs on SageUI's own native X11 windows (Linux) or SDL3 windows (Windows/macOS), renders headless for screenshots, and executes deterministically in unit tests.
3. **Small dependency surface.** Core has zero dependencies. Skia brings SkiaSharp. SDL brings nothing but its own P/Invokes. No binding packages, no XAML stack.

## Layers

```
┌──────────────────────────────────────────────────────────┐
│ samples (Minimal, Gallery, Contacts-MVVM)                │
├──────────────────────────────────────────────────────────┤
│ SageUI (umbrella)   — factories, platform detection      │
├──────────────┬───────────────────┬───────────────────────┤
│ SageUI.Sdl   │ SageUI.Skia       │ SageUI.Headless       │
│ X11/SDL3 win │ Skia rasterizer   │ off-screen + tests    │
├──────────────┴───────────────────┴───────────────────────┤
│ SageUI.Core                                              │
│ geometry · input · theme · Widget + layout containers    │
│ controls · Window/App · overlays · bindings · dialogs    │
│ abstractions: ICanvas/IRenderer/IPlatformBackend         │
└──────────────────────────────────────────────────────────┘
```

Core defines `ICanvas`/`IRenderer`/`IPlatformBackend`/`IWindowBackend` and owns all behavior; backends only produce pixels and events. This is what makes the headless backend identical to the on-screen one — same widget code, same renderer, different buffer.

## The frame pipeline

```
SDL event pump / test session
        │  (input events)
        ▼
Window.Handle*  ──►  OverlayHost (modal/popup capture first)
        │                    │
        ▼                    ▼
   hit test (absolute frames) ──► widget routing (focus, hover, bubble up)
        │
        ▼  (on each frame: App.Frame → dirty windows)
Window.RenderFrame
   ├─ DoLayout:  Content.Measure(clientSize) → Content.Arrange(rect)
   └─ Render:    canvas.Clear(theme.Background)
                 Content.Render(canvas, theme)          (recursive)
                 Overlays.Render(canvas, theme)         (modal, popup, toasts, tooltip)
        │
        ▼
IRenderer.BeginFrame → ICanvas calls → EndFrame → present (SDL blit / PNG)
```

**Layout model.** `Measure(available)` returns a desired size (including margins); `Arrange(frame)` assigns an absolute frame. Containers override `CoreMeasure`/`CoreArrange`. Frames are stored **window-absolute**, which makes hit-testing and rendering coordinate-free — no transform stacks. Layout invalidation is coarse: any invalidation re-measures the whole tree next frame (fine for UI-scale trees; per-subtree caching is the obvious future optimization).

**Rendering model.** Widgets draw with simple primitives (`FillRoundedRect`, `DrawText`, `DrawImage`, …). Text measurement goes through `ITextMetrics`, and wrapping is centralized in `TextLayout` (Core) so labels, text boxes and areas wrap identically. Rendering is dirty-driven: nothing draws between inputs unless an animation requests frames.

**Input model.** Mouse events route to the hit widget; key/text events route from the focused widget and bubble up ancestors until handled (`e.Handled`). Wheel events bubble too (so a `ScrollViewer` sees wheels over its content). Tab/Shift+Tab walk `Focusables()` in tree order.

**Overlays.** `OverlayHost` owns modal dialogs, dropdown popups, toasts and tooltips. It intercepts input before the content tree (modal → popup → content) and renders after it. Dialog hosts are real widget trees built once and arranged per frame.

**Backends.** `IPlatformBackend` (loop, windows, clipboard, clock) + `IWindowBackend` (events, render target) + `IRenderer` (canvas + text metrics + images). SDL: ~700 lines including a hand-written P/Invoke surface (no binding NuGet) and a `NativeLibrary` resolver for versioned sonames. Headless: virtual clock, input simulation, PNG snapshots.

**Data binding.** `Bindings` compiles `vm => vm.Property` expressions into getters, uses reflection for setters, subscribes to `INotifyPropertyChanged` and (for `ObservableCollection`) `INotifyCollectionChanged`. Two-way bindings write back through `Convert.ChangeType`. Each `Bind*` applies immediately so UI and VM start consistent.

## Deliberate v0.1 trade-offs

- **Two render paths behind one `ICanvas`**: software (CPU raster) and GPU (Skia GL backend via `SkiaGpuRenderer`, presented by SDL with vsync) — widgets never know the difference; the `SageUI.Software` library packages the software path for windowless use.
- **Whole-tree relayout on invalidation** — simple and correct; caches can come later.
- **No DPI scaling** — coordinates are client pixels.
- **`ListBox` is virtualized** (visible-window rows only; bounded width sampling) with single/multi-select; **`TextArea` supports selection + clipboard**.
- **Single-threaded UI** — `App.Invoke` exists for cross-thread hand-offs; widgets are not thread-safe.
