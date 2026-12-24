# Packaging and publishing

## The packages

Building this repo produces five NuGet packages (`dotnet pack SageUI.sln`):

| Package | Contents | Depends on |
| --- | --- | --- |
| **SageUI** | Umbrella: `App.Create()`, fluent API, auto platform detection | Core, Skia, Sdl, Headless |
| SageUI.Core | Widgets, layouts, themes, bindings, dialogs, abstractions | — |
| SageUI.Skia | SkiaSharp renderer, fonts, images | Core |
| SageUI.X11 | SageUI's own native X11 backend (Linux, no SDL) | Core, Skia |
| SageUI.Sdl | SDL3 desktop backend | Core, Skia |
| SageUI.Headless | Off-screen backend, test harness, screenshot runner | Core, Skia |

Most apps reference **SageUI** only. Test projects add SageUI.Headless explicitly if they want the test harness without the SDL backend.

```bash
dotnet pack SageUI.sln -c Release
# packages land in src/<Project>/bin/Release/*.nupkg
```

Publish metadata (license, repository URL, tags, readme) is centralized in `Directory.Build.props`.

## Publishing an app

Publish self-contained single-file binaries per platform:

```bash
dotnet publish samples/SageUI.Samples.Contacts -c Release -r linux-x64 --self-contained \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
dotnet publish samples/SageUI.Samples.Contacts -c Release -r win-x64 --self-contained \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
dotnet publish samples/SageUI.Samples.Contacts -c Release -r osx-x64 --self-contained \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

Notes per platform:

- **Linux** — SageUI's X11 backend needs only libX11 (present on every desktop Linux); GPU windows additionally use libGL. No third-party runtime to ship. The SDL3 backend (optional on Linux, required on Windows/macOS) needs `libsdl3-0` or `SDL3.dll` beside the exe.
- **Windows** — place `SDL3.dll` beside the exe (or rely on the user's installed SDL3).
- **macOS** — `libSDL3.dylib` via Homebrew (`brew install sdl3`) or bundled.
- **SkiaSharp natives** — the SkiaSharp.NativeAssets packages include per-OS natives; `PublishSingleFile` with `IncludeNativeLibrariesForSelfExtract` bundles them.
- Headless fallback means a missing SDL3 never crashes the app at startup — it just can't open windows.

## Trimming / AOT

SageUI uses reflection in two places (backend factory resolution in `AppBuilder`, expression compilation in bindings). Light trimming generally works; full NativeAOT is not guaranteed in v0.1. If you trim, keep the backend assemblies referenced directly (call `.Sdl()`/`.Headless()` explicitly) so the reflection-based default resolution isn't needed.

## CI

`.github/workflows/ci.yml` builds, tests and packs on ubuntu-latest (the headless backend means no display is needed for the test suite).
