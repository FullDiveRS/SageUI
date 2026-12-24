# Data binding (MVVM)

SageUI ships first-class MVVM bindings. View models implement `INotifyPropertyChanged`; collections use `ObservableCollection<T>`. Bindings are extension methods — no XAML, no converters, no attributes.

## The pattern

```csharp
public sealed class ContactsViewModel : INotifyPropertyChanged
{
    public ObservableCollection<Contact> Contacts { get; } = [];
    Contact? _selected;

    public Contact? Selected
    {
        get => _selected;
        set { _selected = value; OnPropertyChanged(nameof(Selected)); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    void OnPropertyChanged(string n) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}
```

```csharp
app.OnReady(a =>
{
    var window = a.Windows[0];
    var list = (ListBox)window.Content!.Find("contactList")!;

    list.BindItems(vm.Contacts, c => $"{c.Name} ({c.Group})")   // collection → rows
        .BindSelection(vm, v => v.Selected);                    // selection ↔ VM property
    saveButton.BindEnabled(vm, v => v.CanSave);                 // bool → IsEnabled
    searchBox.BindText(vm, v => v.Filter, twoWay: true);        // text ↔ VM
});
```

## Binding reference

| Extension | Direction | Notes |
| --- | --- | --- |
| `label.BindText(vm, v => v.Name)` | VM → UI | `ToString()` of the value. |
| `button.BindText(vm, v => v.Title)` | VM → UI | Caption. |
| `textBox.BindText(vm, v => v.Name, twoWay: true)` | ↔ | Edits flow back to the VM (string properties). |
| `checkBox.BindChecked(vm, v => v.Agreed)` | ↔ (default) | `BindChecked(…, twoWay: false)` for one-way. |
| `switch.BindChecked(vm, v => v.DarkMode)` | ↔ | |
| `slider.BindValue(vm, v => v.Volume)` | ↔ | double. |
| `progressBar.BindValue(vm, v => v.Progress)` | VM → UI | 0..1 double. |
| `widget.BindEnabled(vm, v => v.CanSave)` | VM → UI | `invert: true` negates. |
| `widget.BindVisible(vm, v => v.HasRows)` | VM → UI | `invert: true` negates. |
| `listBox.BindItems(vm.Items, c => c.Name)` | collection → rows | `INotifyCollectionChanged`-aware (add/remove/clear refresh). |
| `listBox.BindSelection(vm, v => v.Selected)` | ↔ | Reference-equality item matching. |
| `comboBox.BindItems(vm.Groups, g => g.Name)` | collection → rows | |
| `comboBox.BindSelection(vm, v => v.Index)` | ↔ | int index. |
| `widget.Bind(vm, v => v.Anything, vm => apply(vm))` | VM → your code | Escape hatch: runs immediately and on every change. |

All bindings apply **immediately** when created, so the UI starts in sync with the view model.

## Two-way value conversion

Two-way bindings convert between the property type and the widget value (`Convert.ChangeType` semantics) — an `int` property bound to a text box updates from "42" and back. Nullable types are handled.

## Where to bind

Bind in `OnReady` (everything is attached and ready), or right after building your widget tree before `Run()`. Bindings survive widget reuse; re-binding a widget replaces behavior (old subscriptions stay attached to the VM until the widget is garbage-collected — keep one binding per widget).

## A complete example

See `samples/SageUI.Samples.Contacts` — a searchable contact list with add/edit/delete dialogs, live filtering (the VM rebuilds its `Filtered` collection), and a bound status bar. It demonstrates every binding in the table above in ~150 lines.

## Testing MVVM apps

Bindings are plain code — test the view model directly, and use the headless session for interaction tests:

```csharp
searchBox.Text = "ada";                 // or: session.Type("ada")
Assert.Equal(1, vm.Filtered.Count);
```

See [HeadlessTesting](HeadlessTesting.md).
