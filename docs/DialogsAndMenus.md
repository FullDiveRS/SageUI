# Dialogs, menus, popups, toasts and tooltips

All of these are overlays managed by the window's `OverlayHost` (`window.Overlays`). Modals and popups capture input; toasts and tooltips never steal focus.

## Modal dialogs

Modal dialogs dim the window, block input behind them, and return a `Task<object?>` completed with the chosen button's `Value`:

```csharp
var result = await window.Overlays.ShowDialogAsync(new Dialog
{
    Title = "Rename document",
    Content = Ui.VStack(8, Ui.Muted("New name:"), nameBox),
    Width = 420,
    Buttons =
    {
        new DialogButton("Cancel") { Value = null },
        new DialogButton("Rename") { IsPrimary = true, Value = true },
    },
});
```

Only one modal can be open at a time. Focus starts in the first text box (or the first button); Tab cycles inside the dialog; Escape completes with `null`.

## Ready-made dialogs

```csharp
await Dialogs.ShowMessage(window, "About", "SageUI v0.1.0");                    // OK
bool ok = await Dialogs.Confirm(window, "Delete?", "Really delete 3 files?",
                                okText: "Delete", danger: true);                // true/false
string? name = await Dialogs.Prompt(window, "Your name", "Who are you?", "Ada"); // text or null
await Dialogs.ShowError(window, "Oops", "Something went wrong.");               // danger-styled OK
```

They're plain async methods — `ContinueWith`/`await` both work (SageUI is single-threaded; continuations run on the thread pool, so use `Result`/`Wait` in tests or `Invoke` back to the UI loop when mutating widgets from another thread).

Closing programmatically: `window.Overlays.CloseModal(result)`.

## Popups (dropdowns)

`PopupList` powers combo boxes and menu dropdowns. Build your own floating panel:

```csharp
var popup = new PopupList(["Cut", "Copy", "Paste"]);
popup.ItemSelected += (_, i) => Handle(i);
window.Overlays.ShowPopup(popup, anchorRect, popupWidth: 160);
// closes on selection (ItemSelected), Escape, or clicking outside
```

The popup appears below the anchor (flips above when out of room) and is clamped to the window. `window.Overlays.OpenPopup` exposes the active popup; `ClosePopup(popup)` closes it.

## Toasts

```csharp
window.Overlays.ShowToast("Saved successfully.", ToastSeverity.Success);
window.Overlays.ShowToast("Disk almost full", ToastSeverity.Warning, TimeSpan.FromSeconds(5));
```

Stacked bottom-right, fade in/out, auto-expire (3 s default), click to dismiss. `ToastCount` exposes how many are visible (handy in tests).

## Tooltips

Set `widget.Tooltip = "Explains this control"` — after ~600 ms of hover a tooltip appears near the pointer and hides on movement/leave/click.

## Input routing order

1. Modal dialogs (everything else is blocked; Escape cancels).
2. Open popups (outside click dismisses).
3. The content tree (hit-tested widget first, then ancestors — wheel events and key events bubble).
4. Window-level handling (Tab/Shift+Tab focus navigation).
