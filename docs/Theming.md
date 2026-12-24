# Theming

Every widget reads its colors, fonts and metrics from the active `Theme` while rendering, so swapping themes re-skins the whole application instantly.

## Built-in themes

```csharp
App.Create("App").Theme(Theme.Dark()).Window(...).Run();   // charcoal + sage accent (default)
Theme.Light()   // white surfaces, gray borders
Theme.Ocean()   // deep navy + blue accent
```

Switch at runtime:

```csharp
app.Theme = Theme.Light();
foreach (var w in app.Windows) w.InvalidateRender();
```

Per-window overrides: `window.ThemeOverride = Theme.Light();` (or `.Theme(...)` on the window builder).

## What a theme contains

**Palette** — `Background`, `Surface` (controls), `SurfaceHover`, `SurfaceActive`, `Border`, `Text`, `TextMuted`, `Accent` (primary buttons/selection/focus), `AccentHover`, `AccentText`, `Danger`, `Success`, `Warning`, `Selection` (text selection), `Shadow`, `TooltipBackground`, `TooltipText`.

**Typography** — `FontFamily` (empty = platform default stack; respect the `SAGEUI_FONT` env var for a specific font file), `BodyFontSize` (14), `SmallFontSize` (12), `SubHeaderFontSize`, `HeaderFontSize`. Derived fonts: `theme.BodyFont`, `theme.SmallFont`, `theme.HeaderFont` (bold), `theme.SubHeaderFont` (semi-bold).

**Metrics** — `CornerRadius` (6), `ControlHeight` (34), `Spacing` (8), `ControlPadding` (12), `PanelPadding`, `MenuBarHeight` (28), `StatusBarHeight` (26), `RowHeight` (28).

## Custom themes

Subclass or construct and set what you need — everything not set inherits the dark defaults:

```csharp
var brand = new Theme
{
    Background = Color.FromHex("#101418"),
    Surface = Color.FromHex("#171C22"),
    Accent = Color.FromHex("#3E7BFA"),
    AccentHover = Color.FromHex("#5B8DFB"),
    Success = Color.FromHex("#2FB56B"),
    CornerRadius = 10,
    BodyFontSize = 15,
};
App.Create("Branded").Theme(brand)...

// Or derive: clone + tweak
var variant = brand.WithAccent(Color.FromHex("#E5484D"));   // clones and recomputes hover/selection
```

`Theme.Clone()` is a deep copy; `WithAccent(color)` recomputes `AccentHover` and `Selection` from the new accent.

## Colors

`SageUI.Color` is an 8-bit RGBA record with helpers:

```csharp
Color.FromHex("#1E1F22")        // #RGB, #RRGGBB, #AARRGGBB
Color.Rgba(30, 31, 34, 255)
color.WithAlphaF(0.5)           // 0..1 alpha
color.Lerp(other, 0.3)          // blend
color.Darken(0.2).Lighten(0.1)
Color.FromHsl(140, 0.45, 0.42)  // HSL construction
```

## Fonts and CJK text

The Skia backend resolves a font at startup: `SAGEUI_FONT` env var → well-known Linux/Windows/macOS font files → family names (Segoe UI, Helvetica Neue, DejaVu Sans, …). Characters missing from the primary font (e.g. CJK) fall back **per glyph** to any installed system font that covers them — so `Ui.Label("你好 SageUI")` renders correctly on any platform with CJK fonts installed. `SAGEUI_FONT_BOLD` overrides the bold face.

## Animations and continuous rendering

Rendering happens only when something is marked dirty. Widgets that animate (indeterminate `ProgressBar`, the text caret, toasts fading) call `RequestAnimationFrame()` during render, which keeps the frame loop alive; static UIs burn no CPU between inputs.
