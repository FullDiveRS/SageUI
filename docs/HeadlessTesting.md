# Headless testing

SageUI's `HeadlessPlatform` renders windows into memory through the same Skia pipeline used on screen, drives input through simulation APIs, and owns a **virtual clock** — making UI tests fast, deterministic and display-less.

## Creating a session

```csharp
using SageUI;
using SageUI.Headless;

// From a widget tree (window defaults to 800×600, dark theme):
var session = HeadlessTestSession.CreateFromContent(Ui.VStack(button, textBox));

// With a fully configured window:
var session = HeadlessTestSession.Create(
    w => w.Title("Test").Size(640, 480).Content(BuildMyView()),
    width: 640, height: 480, theme: Theme.Light());
```

The session builds the app, runs one frame (layout settles), and exposes:
`session.App`, `session.Platform` (headless), `session.Window` (the first `HeadlessWindow`), `session.Content` (root widget).

## Simulating input

```csharp
session.Click(x, y);                          // press + release at a point
session.Window!.SendMouseMove(120, 40);
session.Window!.SendMouseDown(MouseButton.Left, x, y);
session.Window!.SendMouseUp(MouseButton.Left, x, y);
session.Type("hello");                        // TextInput per character (focus first!)
session.KeyPress(Key.Enter);
session.KeyPress(Key.A, KeyModifiers.Control);
session.SendWheel(x, y, deltaX: 0, deltaY: 2);
session.Window!.SendResize(new Size(500, 400));
```

Typical flow: click into a text box to focus it, then `Type`, then `KeyPress`.

## Virtual time

```csharp
session.AdvanceTime(3500, frames: 6);   // clock jumps 3.5s, then 6 app frames run
```

Timers (`app.Every`), `InvokeLater`, toast expiry, caret blink and animations all read the headless clock — no `Task.Delay`, no flakiness.

## Frames

`session.RunFrames(n)` steps the app loop n times (dispatch queue → timers → render dirty windows). `app.Frame()` is public for manual stepping.

## Snapshots

```csharp
byte[] png = session.SnapshotPng();                 // current frame as PNG
string path = session.SaveSnapshot("/tmp/out.png"); // renders + writes to file
```

Decode with SkiaSharp and assert on pixels:

```csharp
var bitmap = SKBitmap.Decode(session.SnapshotPng());
var pixel = bitmap.GetPixel((int)button.Frame.Center.X, (int)button.Frame.Center.Y);
Assert.Equal(theme.Accent.R, pixel.Red);
```

`HeadlessWindow.CapturePng()` does the same through the backend.

## A complete interaction test

```csharp
[Fact]
public void Confirm_dialog_deletes_the_contact()
{
    var vm = new ContactsViewModel();
    using var session = HeadlessTestSession.Create(w => w.Content(BuildContactsView(vm)));

    session.Click(deleteButton.Frame.Center.X, deleteButton.Frame.Center.Y); // opens Confirm
    var rect = session.App.Windows[0].Overlays.ModalDialogRect!.Value;
    session.Click(rect.Right - 16 - 48, rect.Bottom - 16 - 17);              // the OK button

    Assert.Equal(0, vm.Contacts.Count);
    Assert.Equal("0 contacts", vm.Status);
}
```

## Locating things to click

- Name widgets (`.Name("saveButton")`) and `window.Content!.Find(name)`.
- Use `widget.Frame.Center` after one `RunFrames()` — frames are window-absolute.
- Dialog buttons sit right-aligned inside the dialog rect: OK center ≈ `(rect.Right - 64, rect.Bottom - 33)` for the default 96 px buttons.

## Running the framework's own tests

```bash
dotnet test tests/SageUI.Tests
```

71 tests cover geometry, layout math, focus, text editing, bindings, dialogs, menus, toasts and pixel-level rendering.
