# The widget catalog

Every widget lives in the `SageUI` namespace; `Ui.*` factories give you the most common ones. All widgets share the fluent configuration surface documented in [Layout](Layout.md) (`Margin`, `Width`, `AlignH`, `OnClick`, `Tooltip`, `Name`, …).

## Text

### Label — `Ui.Label(text)` / `Ui.H1`, `Ui.H2`, `Ui.Muted`, `Ui.Text`

```csharp
Ui.H1("Big title")                                  // bold, HeaderFontSize
Ui.Muted("secondary text")                          // muted color
new Label(longText) { Wrap = true }                 // word-wraps at the arranged width
new Label("right") { Align = TextAlignment.End }
new Label("accent") { TextColor = theme.Accent, FontSize = 18, FontWeight = FontWeight.SemiBold }
```

Ellipsizes when it would overflow (unless wrapping).

### TextBox — `Ui.TextField(initial)`

Single-line editing with selection, clipboard (Ctrl+C/X/V/A), word jumps (Ctrl+←/→), Home/End, placeholder and password masking:

```csharp
Ui.TextField().Placeholder("Search…").Flex(1)
    .OnChanged((box, text) => filter = text)
    .OnSubmit((box, text) => Commit())              // Enter key
new TextBox("hunter2").Password()
new TextBox("locked").ReadOnly()
box.SelectAll(); box.SelectedText; box.CaretIndex;
```

### TextArea — `Ui.TextArea(text)`

A full multi-line editor: word wrap, selection (mouse drag, Shift+arrows with word jumps via Ctrl, Ctrl+A), clipboard (Ctrl+C/X/V, multi-line paste), PageUp/PageDown, Tab inserts spaces, auto-scroll, placeholder, read-only mode and a blinking caret.

```csharp
new TextArea("# Notes\n- item one").With(a => a.Height = 180)
area.SelectAll();
area.SelectedText;           // selection API mirrors TextBox
area.OnChanged((a, text) => draft = text);


## Buttons & toggles

### Button — `Ui.Button(text)`

```csharp
Ui.Button("Save").Primary().OnClick(Save)     // accent fill
Ui.Button("Delete").Danger().OnClick(Delete)  // red fill
Ui.Button("Default")                          // surface fill
button.InvokeClick();                         // programmatic click
```

Renders hover/pressed/disabled states; raises `Clicked` on press+release over the same widget.

### CheckBox — `Ui.CheckBox(text, isChecked)`

Toggles on click or Space/Enter when focused. `IsChecked`, `OnChanged((cb, value) => …)`.

### Switch — `Ui.Switch(isChecked)`

Pill toggle with the same API as CheckBox.

## Pickers

### Slider — `Ui.Slider(min, max, value)`

```csharp
Ui.Slider(0, 100, 42).Range(0, 500).OnChanged((s, v) => volume = v)
slider.Step = 5;                  // rounding step (0 = continuous)
slider.Orientation = Orientation.Vertical;
```

Drag with the mouse; arrow keys/Home/End when focused.

### ComboBox — `Ui.ComboBox("A", "B", "C")`

Dropdown popup below the control. `SelectedIndex`, `SelectedItem`, `SelectionChanged`, `Placeholder`. Keyboard: Enter/Down opens, arrows navigate, Enter selects, Escape closes. Accepts any objects + `DisplayText` formatter.

### ListBox — virtualized, single or multi-select

The list is **virtualized**: only visible rows are measured, rendered and hit-tested, and auto-width samples a bounded prefix (`WidthSampleLimit`, default 200) — lists with hundreds of thousands of items stay smooth.

```csharp
var list = new ListBox(items)          // IReadOnlyList<object?>
{
    RowHeight = 30,
    SelectionMode = ListBoxSelectionMode.Multiple,   // Ctrl+click toggles, Shift+click ranges, Ctrl+A
    DisplayText = item => ((Contact)item!).Name,
};
list.SelectedIndex = 0;
list.SelectedIndices;                  // all selected rows, sorted
list.SelectedItems;                    // the items behind them
list.SetSelectedIndices([1, 3, 7]);    // programmatic selection
list.ClearSelection();
list.OnSelect((lb, i) => ShowDetails(i));      // primary selection changed
list.SelectedIndicesChanged += lb => RefreshCount();
list.OnActivate((lb, i) => EditItem(i));       // double click or Enter
```

Scrolls with the wheel, keyboard navigation (arrows/PageUp/PageDown/Home/End/Enter — Shift extends in multi-select), selection highlight, overflow scrollbar.

## Progress

### ProgressBar — `Ui.ProgressBar(0.7)`

```csharp
Ui.ProgressBar(0.25)                       // determinate, value 0..1
Ui.ProgressBar().Indeterminate()           // animated sweep (drives frames automatically)
```

## Image — `Ui.Image(path)`

```csharp
new Image("logo.png") { Fit = ImageFit.Contain }   // Stretch / Contain / Cover / Center
image.LoadBytes(pngBytes);                          // decode from PNG/JPEG bytes
image.Width = 120;                                  // fix one dimension, aspect preserved
```

Decoded through the active renderer; missing files render nothing (safe).

## Chrome

### MenuBar

```csharp
new MenuBar()
    .Add(new Menu("File")
        .AddItem("New", _ => NewFile())
        .AddToggle("Autosave", isChecked: true, cmd => autosave = cmd.IsChecked)
        .Add(MenuItem.Separator())
        .AddItem("Exit", _ => app.Quit()))
    .Add(new Menu("Help").AddItem("About", ShowAbout));
```

Dropdowns open on click, switch "sticky" when dragging across titles, close on Escape or outside click.

### StatusBar

```csharp
var status = new StatusBar();
status.AddLeft("Ready");                       // returns the Label for later updates
status.AddRight("v0.1.0");
status.AddLeft(customWidget);
```

## Overlays

- `window.Overlays.ShowToast("Saved!", ToastSeverity.Success)` — bottom-right notification; auto-expires, click to dismiss. Severities: Info, Success, Warning, Error.
- Tooltips — set `widget.Tooltip = "text"`; appears after ~600 ms of hover.
- Dialogs — see [DialogsAndMenus](DialogsAndMenus.md).

## Finding widgets

Give a widget a `Name` and find it later: `window.Content!.Find("saveButton")` — handy in `OnReady` and in tests.
