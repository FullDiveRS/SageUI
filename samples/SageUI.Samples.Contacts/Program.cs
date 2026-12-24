namespace SageUI.Samples.Contacts;

/// <summary>
/// A small but complete MVVM application: searchable contact list with add, edit and delete.
/// Shows SageUI's data bindings, dialogs, keyboard support and status bar working together.
/// Run: dotnet run --project samples/SageUI.Samples.Contacts
/// Screenshot: dotnet run --project samples/SageUI.Samples.Contacts -- --screenshot contacts.png
/// </summary>
public static class Program
{
    static readonly string[] Groups = ["Friends", "Work", "Family"];

    public static int Main(string[] args)
    {
        var vm = new ContactsViewModel();

        var searchBox = new TextBox().Placeholder("Search contacts…").Flex(1);
        var contactList = new ListBox { RowHeight = 30 };
        var editButton = new Button("Edit");
        var deleteButton = new Button("Delete").Danger();
        App app = null!;

        Widget BuildRoot()
        {
            var header = Ui.HStack(
                Ui.H1("Contacts"),
                Ui.Spacer(),
                Ui.Button("+ New").Primary().OnClick(() => ShowContactDialog(vm, existing: null)));

            var toolbar = Ui.HStack(10,
                searchBox,
                editButton.OnClick(() => ShowContactDialog(vm, existing: vm.Selected)),
                deleteButton.OnClick(() => DeleteSelected(vm)));

            var hint = Ui.Muted("Double-click a contact to edit · Delete key removes the selection");

            var mainColumn = Ui.VStack(12, header, toolbar, hint, contactList.Flex(1)).Padding(16);

            var statusBar = new StatusBar();
            statusBar.AddLeft(new Label("").Name("statusLabel"));

            var root = new Panel(new DockPanel()
                .Add(statusBar.With(s => s.Dock = Dock.Bottom))
                .Add(mainColumn));

            // Keyboard shortcut: Delete removes the selected contact.
            root.OnKeyDown((_, e) =>
            {
                if (e.Key == Key.Delete && vm.Selected != null)
                {
                    DeleteSelected(vm);
                    e.Handled = true;
                }
            });
            return root;
        }

        var builder = App.Create("SageUI Contacts")
            .Theme(Theme.Dark())
            .OnReady(a =>
            {
                app = a;
                var window = a.Windows[0];

                // ── MVVM bindings ────────────────────────────────────────
                searchBox.BindText(vm, v => v.Search, twoWay: true);
                contactList.BindItems(vm.Filtered, c => $"{c.Name}   ({c.Group})")
                           .BindSelection(vm, v => v.Selected);
                editButton.BindEnabled(vm, v => v.HasSelection);
                deleteButton.BindEnabled(vm, v => v.HasSelection);

                // Status label binding (found by name).
                var statusLabel = (Label)window.Content!.Find("statusLabel")!;
                statusLabel.BindText(vm, v => v.Status);
            })
            .Window(w => w
                .Title("Contacts — SageUI MVVM Sample")
                .Size(760, 520)
                .MinSize(520, 380)
                .Content(BuildRoot()));

        contactList.OnActivate((_, _) => ShowContactDialog(vm, existing: vm.Selected));

        return SageUI.Headless.HeadlessRunner.RunOrScreenshot(builder, args, frames: 30);

        // ── Actions ──────────────────────────────────────────────────────────

        void ShowContactDialog(ContactsViewModel model, Contact? existing)
        {
            var window = app.Windows[0];
            var nameBox = new TextBox(existing?.Name ?? "").Placeholder("Full name");
            var emailBox = new TextBox(existing?.Email ?? "").Placeholder("name@example.com");
            var groupBox = new ComboBox(Groups)
            {
                SelectedIndex = Math.Max(0, Array.IndexOf(Groups, existing?.Group ?? "Friends")),
            };

            var dialog = new Dialog
            {
                Title = existing == null ? "New contact" : $"Edit {existing.Name}",
                Content = Ui.VStack(10,
                    Ui.VStack(4, Ui.Muted("Name"), nameBox),
                    Ui.VStack(4, Ui.Muted("E-mail"), emailBox),
                    Ui.VStack(4, Ui.Muted("Group"), groupBox)),
                Width = 420,
            };
            dialog.Buttons.Add(new DialogButton("Cancel") { Value = false });
            dialog.Buttons.Add(new DialogButton(existing == null ? "Add" : "Save")
            {
                IsPrimary = true,
                Value = true,
            });

            _ = window.Overlays.ShowDialogAsync(dialog).ContinueWith(t =>
            {
                if (t.Result is not true) return;
                if (existing == null)
                    model.Add(nameBox.Text.Trim(), emailBox.Text.Trim(), Groups[groupBox.SelectedIndex]);
                else
                {
                    existing.Name = nameBox.Text.Trim();
                    existing.Email = emailBox.Text.Trim();
                    existing.Group = Groups[groupBox.SelectedIndex];
                    model.Refresh();
                }
            }, TaskScheduler.Default);
        }

        void DeleteSelected(ContactsViewModel model)
        {
            if (model.Selected is not { } contact) return;
            var window = app.Windows[0];
            _ = Dialogs.Confirm(window, "Delete contact",
                    $"Remove '{contact.Name}' ({contact.Email}) from your contacts?",
                    okText: "Delete", danger: true)
                .ContinueWith(t =>
                {
                    if (t.Result) model.DeleteSelected();
                }, TaskScheduler.Default);
        }
    }
}
