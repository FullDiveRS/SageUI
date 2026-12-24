# Hardware access (graphics, audio, input)

The `SageUI.Software.Hardware` namespace (part of the **SageUI.Software** package, v0.3+) provides **direct access to the graphics, audio and input devices** behind the UI. It is built on SDL3, loaded dynamically and initialized opt-in: software rendering, off-screen rendering and all of SageUI keep working with zero native dependencies, and every hardware API degrades gracefully — `Hardware.IsAvailable` reports capability, and using an unavailable subsystem throws a descriptive `HardwareUnavailableException` instead of crashing.

## Quick start

```csharp
using SageUI.Software.Hardware;

Hardware.Initialize(HardwareSubsystems.All);   // opt-in; returns the set that initialized

// Graphics: displays + GPU identity (a real GL context probe, not cached metadata)
var displays = Hardware.Graphics.EnumerateDisplays();   // name, bounds, dpi, primary
var gpu = Hardware.Graphics.QueryGpu();                 // vendor / renderer / GL version / IsSoftware

// Audio: PCM playback and capture on the real sound devices
using var playback = Hardware.Audio.OpenPlayback(48000, 2);
playback.Queue(mySamples);      // short[] or float[] PCM, volume-scaled
playback.Play();
var beep = Hardware.Audio.Beep(440, 300);               // built-in sine tone generator
using var mic = Hardware.Audio.OpenCapture(48000, 1);
short[] captured = new short[4800];
var read = mic.Read(captured);

// Input: raw device polling, independent of widget focus and the UI event model
Hardware.Input.Poll();                                  // pump + snapshot (non-destructive to the app loop)
if (Hardware.Input.Keyboard.IsDown(ScanCode.Space)) { }
var mouse = Hardware.Input.Mouse.Position;
foreach (var pad in Hardware.Input.Controllers)
{
    var x = pad.AxisNormalized(ControllerAxis.LeftX);
    pad.Rumble(0.4, 0.2, 150);
}

Hardware.Shutdown();
```

There is also a one-liner capability report for diagnostics: `Hardware.Describe()` — the same text the HardwareDemo sample and the Widget Gallery's *Hardware* panel show.

## Design notes

- **Dynamic SDL3**: the binding resolves `libSDL3.so.0` / `SDL3.dll` at runtime. No machine without SDL3 breaks; `Hardware.IsAvailable` is simply false.
- **Graceful audio**: audio streams replace SDL2's device-queue API — `OpenPlayback`/`OpenCapture` open SDL3 device streams that keep the requested PCM format exactly. When a machine has no usable sound stack (SDL3 fails audio subsystem init where SDL2 did not), the layer transparently re-initializes SDL with its *dummy* driver via the `SDL_AUDIO_DRIVER` hint (SDL3 renamed it from `SDL_AUDIODRIVER`), so the same code runs on headless CI hosts.
- **Non-destructive polling**: `Hardware.Input.Poll()` pumps SDL events without consuming them, so it is safe to call from a timer alongside a running SageUI app loop.
- **GPU identification**: `QueryGpu()` creates a hidden 1×1 OpenGL context and reads `glGetString` **through `SDL_GL_GetProcAddress`** (guaranteed to match the current context; SDL3 returns `bool` from most calls, so P/Invoke signatures matter). When SDL3 is missing entirely, the probe falls back to a direct Xlib/GLX path (XOpenDisplay + glXChooseVisual + glXGetString), so GPU identification works with SageUI's own X11 backend too. On software-GL machines it honestly reports e.g. *llvmpipe* with `IsSoftware = true`.
- **Thread model**: the facade is single-threaded by design (UI thread); `AudioPlayback` internally consumes samples on SDL's own audio thread.

## API map

| Type | Purpose |
| --- | --- |
| `Hardware` | Facade: `Initialize`, `Shutdown`, `IsAvailable`, `Describe`, `Audio` / `Graphics` / `Input` |
| `HardwareSubsystems` | Flags: `Video`, `Audio`, `Input`, `All` |
| `GraphicsService` | `EnumerateDisplays()`, `QueryGpu()`, `HasDisplay` |
| `DisplayInfo`, `GpuInfo` | Display bounds/content-scale/name; GPU vendor/renderer/version/`IsSoftware` |
| `AudioService` | Device enumeration, `OpenPlayback`, `OpenCapture`, `Beep` |
| `AudioPlayback`, `AudioCapture` | PCM queueing/drain; PCM reading; pause/play/ volumes |
| `InputService` | `Poll()`, `Keyboard`, `Mouse`, `Controllers` |
| `KeyboardState`, `MouseState` | Raw key scancodes (512-entry state array), pointer position/buttons |
| `HardwareController` | Instance id, buttons, axes, `Rumble` (SDL3 gamepad API) |
| `ScanCode`, `HardwareMouseButton`, `ControllerButton`, `ControllerAxis` | Raw device enums (SDL numbering) |

## Demo

`samples/SageUI.Samples.HardwareDemo` — a small window with the live capability report, tone-generator buttons, input polling and the display/GPU device list.

```bash
dotnet run --project samples/SageUI.Samples.HardwareDemo
```

See `docs/SoftwareRendering.md` for the software-rendering side of the same package.
