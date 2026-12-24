# Platform backends

SageUI separates **what** is drawn (widgets in `SageUI.Core`) from **where** it is drawn (a renderer) and **which OS window** shows it (a platform backend). Everything fits three small interfaces.

## The pieces

```
App ──► Window ──► IWindowBackend (SDL3 window / headless bitmap)
      ──► IRenderer    (SkiaSharp — rasterizes ICanvas calls)
      ──► IPlatformBackend (event loop, window creation, clipboard, clock)
```

- **`IRenderer`** — `BeginFrame(w, h, externalBuffer?, rowBytes?, format?)` hands back an `ICanvas` that widgets draw into (rects, rounded rects, lines, text, images). Skia rasterizes either into an external pixel buffer owned by a window backend (SDL surface) or into an internal bitmap (headless/snapshots).
- **`IPlatformBackend`** — creates windows (`WindowSpec`), runs the event loop (`RunLoop(Action onFrame)` — the app renders dirty windows inside the callback), provides the clipboard and a monotonic clock.
- **`IWindowBackend`** — client size, title, visibility, a `IRenderTarget` (`Render(size, draw)` + `Snapshot()`), and the input events (KeyDown/Up, TextInput, MouseDown/Up/Move, Wheel, Resized, CloseRequested). Input events are plain callbacks the `Window` class routes to the widget tree.

## The two shipped backends

### SageUI.Sdl — real desktop windows

- Loads `libSDL3.so.0` / `SDL3.dll` / `libSDL3.dylib` via a `NativeLibrary` resolver (no C# binding package; a handful of P/Invokes live in `SdlNative.cs`). **v0.4 targets the SDL3 API** (SDL 3.2+; verified against 3.4.20): 128-byte event union parsed by offsets, direct window events (no `SDL_WINDOWEVENT` umbrella), Uint64 window flags, per-window text input, and stream-based audio in the hardware layer.
- Window creation with title/size/min-size/resizable flags; SDL window events (resize, close, expose) map to backend events.
- Rendering: Skia rasterizes into the SDL window surface pixels, then `SDL_UpperBlit` + `SDL_UpdateWindowSurface` present it. Surface pixel format (`ARGB8888`/`BGRA8888`) is detected at runtime and mapped to the matching Skia color type.
- Text input via `SDL_StartTextInput` and `SDL_TEXTINPUT` events; clipboard via `SDL_SetClipboardText`/`SDL_GetClipboardText`.
- Keycodes map 1:1 to the `SageUI.Key` enum (SDL keycodes, scancode-masked specials).
- Requirements: `libsdl3-0` (Debian/Ubuntu), SDL3 runtime on Windows/macOS.

### GPU-accelerated path (SageUI.Sdl, .Gpu())

`SdlPlatform(enableGpu: true)` (or `AppBuilder.Gpu()`) creates windows with an **OpenGL context** and draws through Skia's GL backend (`SkiaGpuRenderer` → `GRContext` → default framebuffer), presenting with `SDL_GL_SwapWindow` under vsync. A 1×1 hidden probe window runs at platform initialization; when no GL stack exists (headless machine, missing drivers) `GpuActive` reports false and windows silently take the CPU path — apps never crash for lack of a GPU. Pixel output is theme-identical to the software path.

### Hardware access (SageUI.Software.Hardware)

Beyond windowing, the `Hardware` facade (v0.3+) opens the devices directly: display/GPU enumeration, PCM audio playback/capture, and raw keyboard/mouse/controller polling — see `docs/HardwareAccess.md`. It complements the platform backends: the backends deliver events to widgets; the hardware layer reads the devices themselves.

### SageUI.Headless — deterministic off-screen

- Windows are `SKBitmap`s; `Render` draws through Skia into the bitmap, `Snapshot()` encodes PNG.
- No OS interaction: input arrives via `Send*`/`Click`/`Type`/`KeyPress` simulation methods; time is a virtual clock advanced by the test.
- Used by `SageUI.Headless.HeadlessRunner` (sample `--screenshot` mode) and `HeadlessTestSession` (tests).

## Auto-detection

`AppBuilder.Build()` resolves the platform in this order: explicit `.Platform(...)` → `.Sdl()`/`.Headless()` choice → `AppDefaults.PlatformFactory` (set by the umbrella package) → `HeadlessRunner`'s fallback (env var → no-display check → SDL attempt via registered factory/reflection → headless). The umbrella package's module initializer plus each backend's own self-registration mean any reference graph gets working defaults.

## Writing a custom backend

Implement the three interfaces, then `App.Create("App").Platform(myBackend).Renderer(myRenderer)`.

1. **Minimal platform**: `CreateWindow` returns your window object; `RunLoop` pumps OS events, translates them to the window's events, then calls `onFrame()` once per iteration; `Quit` breaks the loop; `NowMilliseconds` returns a monotonic clock.
2. **Rendering**: your `IRenderTarget.Render(size, draw)` calls `renderer.BeginFrame(...)` with either an external buffer you own (fastest — SDL does this) or lets the renderer allocate; call `draw(canvas)`, then `renderer.EndFrame()` and present.
3. **Input**: translate OS events into `KeyEvent`/`MouseEvent`/`WheelEventArgs`/`TextInputEventArgs` and invoke the window backend's events; `Window` handles the rest (routing, focus, hover, overlays).

Also worth implementing: `Dispose` cleanup for windows/surfaces, and `Snapshot()` if a screenshot path makes sense.

See `src/SageUI.Sdl/` (real-world example: ~700 lines including interop) and `src/SageUI.Headless/` (minimal example).
