# Layout in SageUI

SageUI layout is a two-phase measure/arrange pass over the widget tree, recomputed whenever anything invalidates (`widget.InvalidateLayout()` — property setters call it for you). Widgets expose:

- **Width / Height** — fixed size; `NaN` (default) means "decide for yourself".
- **Min/MaxWidth, Min/MaxHeight** — clamping constraints.
- **Margin** — outer spacing (added around the widget, part of its desired size).
- **HorizontalAlignment / VerticalAlignment** — `Left/Center/Right/Stretch` and `Top/Center/Bottom/Stretch`; `Stretch` (the default) fills the slot.
- **Flex** — weight for sharing leftover space in stacks.
- **Dock** — which edge a child claims inside a `DockPanel`.
- **At(x, y)** — absolute positioning inside a `Panel`.

Explicit `Width`/`Height` always beat `Stretch` (WPF-style semantics), and they also constrain the measure pass — so a wrapping label with `Width(200)` wraps at 200 px during measure, producing the correct height.

## Stacks — `Ui.VStack` / `Ui.HStack`

```csharp
Ui.VStack(8,                                    // 8px gap between children
    Ui.H1("Settings"),
    Ui.HStack(8,                                // nested rows
        Ui.Muted("Volume:").Width(60),
        Ui.Slider(0, 100, 40).Flex(1),          // slider takes all leftover width
        Ui.Muted("40")),
    Ui.Spacer(),                                // pushes everything below to the bottom
    Ui.HStack(Ui.Button("Cancel"), Ui.Button("Save").Primary()))
    .Padding(16);
```

- Children without flex get their natural size on the main axis.
- Children with `Flex(w)` split the leftover main-axis space proportionally (`Spacer()` is a flex-1 empty view).
- Cross-axis: `Stretch` fills, otherwise alignment centers/edges the natural size.
- `Background`, `CornerRadius` and `Padding` make stacks usable as cards.

## Grid

```csharp
var grid = new Grid().Columns("120", "Auto", "*").Rows("Auto", "*")
    .Add(nameLabel.Cell(0, 0), 0, 0)
    .Add(nameBox.Cell(1, 0), 1, 0)
    .Add(details.Cell(0, 1, 2, 1), 0, 1, 2, 1)   // spans two columns
    .Spacing(6)
    .Padding(12);
```

Column/row sizes accept four notations: `"120"` (pixels), `"*"` (fill leftover), `"2*"` (double share), `"Auto"` (fit content), and `"45%"` (percentage of the leftover share). Spans are honored; auto columns measure the widest single-cell child.

## DockPanel

Children claim edges in order; the **last visible child fills the rest**:

```csharp
new DockPanel()
    .Add(menuBar.With(m => m.Dock = Dock.Top))
    .Add(statusBar.With(s => s.Dock = Dock.Bottom))
    .Add(mainContent)          // fills what's left
    .Spacing(0)
    .Padding(0);
```

Set `LastChildFill = false` to opt out.

## Panel (free-form)

```csharp
var panel = new Panel { Background = theme.Surface, CornerRadius = 8, Padding = 12 };
panel.Add(new Image("logo.png"), 20, 10);      // absolute
panel.Add(centeredBadge);                      // aligned (default stretch)
```

## ScrollViewer

```csharp
new ScrollViewer(content) { VerticalScrollEnabled = true, HorizontalScrollEnabled = false }
```

- Wheel scrolling works wherever the pointer is over the content (wheel events bubble).
- Scrollbars appear when content overflows; the thumb is draggable.
- `ScrollX`/`ScrollY` are settable and clamped; `MaxScrollX`/`MaxScrollY` report the overflow.

## Debugging layout

Set `SAGEUI_DEBUG_LAYOUT=1` on any sample using `--screenshot` to print the whole tree with computed frames:

```bash
SAGEUI_DEBUG_LAYOUT=1 dotnet run --project samples/SageUI.Samples.Gallery -- --screenshot out.png
```

Programmatically: `widget.DebugDump(Console.Out)` prints the subtree with `Frame`/`DesiredSize`.
