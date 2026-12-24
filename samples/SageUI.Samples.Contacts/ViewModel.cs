using System.Collections.ObjectModel;
using System.ComponentModel;

namespace SageUI.Samples.Contacts;

/// <summary>One contact row (the view model's data item).</summary>
public sealed class Contact
{
    public Contact(string name, string email, string group)
    {
        Name = name;
        Email = email;
        Group = group;
    }

    /// <summary>Display name.</summary>
    public string Name { get; set; } = "";

    /// <summary>E-mail address.</summary>
    public string Email { get; set; } = "";

    /// <summary>Group (Friends, Work, Family…).</summary>
    public string Group { get; set; } = "Friends";

    /// <inheritdoc />
    public override string ToString() => Name;
}

/// <summary>
/// Main view model: observable contact list, selection, search filter and CRUD commands.
/// Demonstrates SageUI's MVVM bindings end to end.
/// </summary>
public sealed class ContactsViewModel : INotifyPropertyChanged
{
    /// <summary>All contacts.</summary>
    public ObservableCollection<Contact> Contacts { get; } =
    [
        new("Ada Lovelace", "ada@example.com", "Work"),
        new("Grace Hopper", "grace@example.com", "Work"),
        new("Alan Turing", "alan@example.com", "Friends"),
        new("Katherine Johnson", "kj@example.com", "Work"),
        new("Linus Torvalds", "linus@example.com", "Friends"),
        new("Margaret Hamilton", "mh@example.com", "Family"),
    ];

    Contact? _selected;
    string _search = "";
    string _status = "6 contacts";

    /// <summary>The selected contact, or null.</summary>
    public Contact? Selected
    {
        get => _selected;
        set
        {
            if (_selected != value)
            {
                _selected = value;
                OnPropertyChanged(nameof(Selected));
                OnPropertyChanged(nameof(HasSelection));
            }
        }
    }

    /// <summary>Search filter text; typing filters the list live.</summary>
    public string Search
    {
        get => _search;
        set
        {
            if (_search != value)
            {
                _search = value;
                OnPropertyChanged(nameof(Search));
                ApplyFilter();
            }
        }
    }

    /// <summary>Status line text (bound to the status bar).</summary>
    public string Status
    {
        get => _status;
        set
        {
            if (_status != value)
            {
                _status = value;
                OnPropertyChanged(nameof(Status));
            }
        }
    }

    /// <summary>Whether a contact is selected (drives button enablement).</summary>
    public bool HasSelection => Selected != null;

    /// <summary>Initializes the filter view.</summary>
    public ContactsViewModel() => ApplyFilter();

    void ApplyFilter()
    {
        // Replace the observable collection contents in place to exercise change notifications.
        var term = _search.Trim();
        var visible = Contacts.Where(c => term.Length == 0
            || c.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || c.Email.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        // Simplest robust approach: rebuild the filtered list in a second collection.
        Filtered.Clear();
        foreach (var c in visible) Filtered.Add(c);
        if (Selected != null && !visible.Contains(Selected)) Selected = null;
        Status = $"{visible.Count} of {Contacts.Count} contacts";
    }

    /// <summary>The filtered contact list shown in the UI.</summary>
    public ObservableCollection<Contact> Filtered { get; } = [];

    /// <summary>Adds a new contact and selects it.</summary>
    public void Add(string name, string email, string group)
    {
        var contact = new Contact(name, email, group);
        Contacts.Add(contact);
        Filtered.Add(contact);
        Selected = contact;
        Status = $"Added '{name}' — {Contacts.Count} contacts";
    }

    /// <summary>Deletes the selected contact.</summary>
    public void DeleteSelected()
    {
        if (Selected is not { } contact) return;
        Contacts.Remove(contact);
        Filtered.Remove(contact);
        Selected = null;
        Status = $"Deleted '{contact.Name}' — {Contacts.Count} contacts";
    }

    /// <summary>Re-applies the filter (call after editing a contact in place).</summary>
    public void Refresh() => ApplyFilter();

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    void OnPropertyChanged(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
