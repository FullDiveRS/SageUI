using System.Collections.ObjectModel;
using System.ComponentModel;
using SageUI;
using SageUI.Headless;

namespace SageUI.Tests;

public class BindingTests : IDisposable
{
    sealed class Vm : INotifyPropertyChanged
    {
        string _name = "Ada";
        bool _enabled = true;
        bool _agreed;
        double _volume = 40;
        Contact? _selected;
        string _status = "ready";

        public string Name
        {
            get => _name;
            set { _name = value; OnChanged(nameof(Name)); }
        }

        public bool Enabled
        {
            get => _enabled;
            set { _enabled = value; OnChanged(nameof(Enabled)); }
        }

        public bool Agreed
        {
            get => _agreed;
            set { _agreed = value; OnChanged(nameof(Agreed)); }
        }

        public double Volume
        {
            get => _volume;
            set { _volume = value; OnChanged(nameof(Volume)); }
        }

        public Contact? Selected
        {
            get => _selected;
            set { _selected = value; OnChanged(nameof(Selected)); }
        }

        public string Status
        {
            get => _status;
            set { _status = value; OnChanged(nameof(Status)); }
        }

        public ObservableCollection<Contact> Items { get; } =
        [new("Ada Lovelace", "ada@x", "Work"), new("Alan Turing", "alan@x", "Friends")];

        public event PropertyChangedEventHandler? PropertyChanged;

        void OnChanged(string n) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    }

    sealed class Contact
    {
        public Contact(string name, string email, string group) => Name = name;
        public string Name { get; }
        public override string ToString() => Name;
    }

    readonly Vm _vm = new();
    HeadlessSession? _session;

    HeadlessSession Session(Widget content)
    {
        _session?.Dispose();
        _session = HeadlessTestSession.CreateFromContent(content);
        return _session;
    }

    public void Dispose() => _session?.Dispose();

    [Fact]
    public void TextBox_TwoWay_Binding_Updates_Vm_And_Control()
    {
        var box = new TextBox();
        Session(Ui.VStack(box));
        box.BindText(_vm, v => v.Name, twoWay: true);
        Assert.Equal("Ada", box.Text);

        box.Text = "Grace"; // UI → VM
        Assert.Equal("Grace", _vm.Name);

        _vm.Name = "Alan"; // VM → UI
        Assert.Equal("Alan", box.Text);
    }

    [Fact]
    public void Label_OneWay_Binding_Follows_Vm()
    {
        var label = new Label();
        Session(Ui.Panel(label));
        label.BindText(_vm, v => v.Name);
        Assert.Equal("Ada", label.Text);
        _vm.Name = "New";
        Assert.Equal("New", label.Text);
    }

    [Fact]
    public void Enabled_Binding_Disables_Button()
    {
        var button = new Button("Save");
        Session(Ui.Panel(button));
        button.BindEnabled(_vm, v => v.Enabled);
        Assert.True(button.IsEnabled);
        _vm.Enabled = false;
        Assert.False(button.IsEnabled);
    }

    [Fact]
    public void CheckBox_TwoWay_Binding()
    {
        var checkBox = new CheckBox("Agree");
        Session(Ui.Panel(checkBox));
        checkBox.BindChecked(_vm, v => v.Agreed);
        Assert.False(checkBox.IsChecked);
        checkBox.IsChecked = true;
        Assert.True(_vm.Agreed);
        _vm.Agreed = false;
        Assert.False(checkBox.IsChecked);
    }

    [Fact]
    public void Slider_TwoWay_Binding()
    {
        var slider = Ui.Slider(0, 100, 0);
        Session(Ui.Panel(slider));
        slider.BindValue(_vm, v => v.Volume);
        Assert.Equal(40, slider.Value, 1);
        slider.Value = 80;
        Assert.Equal(80, _vm.Volume, 1);
        _vm.Volume = 10;
        Assert.Equal(10, slider.Value, 1);
    }

    [Fact]
    public void ListBox_BindItems_Tracks_Observable_Collection()
    {
        var listBox = new ListBox();
        Session(Ui.Panel(listBox));
        listBox.BindItems(_vm.Items, c => c.Name);
        Assert.Equal(2, listBox.Items.Count);
        _vm.Items.Add(new Contact("Grace Hopper", "g@x", "Work"));
        Assert.Equal(3, listBox.Items.Count);
        _vm.Items.RemoveAt(0);
        Assert.Equal(2, listBox.Items.Count);
        Assert.Equal("Alan Turing", listBox.Items[0]?.ToString());
    }

    [Fact]
    public void ListBox_Selection_Binding_Syncs_Both_Ways()
    {
        var listBox = new ListBox();
        Session(Ui.Panel(listBox));
        listBox.BindItems(_vm.Items, c => c.Name)
               .BindSelection(_vm, v => v.Selected);
        listBox.SelectedIndex = 1;
        Assert.Equal("Alan Turing", _vm.Selected?.Name);
        _vm.Selected = _vm.Items[0];
        Assert.Equal(0, listBox.SelectedIndex);
    }

    [Fact]
    public void Generic_Bind_Escape_Hatch_Runs_On_Property_Change()
    {
        var label = new Label();
        Session(Ui.Panel(label));
        var runs = 0;
        label.Bind(_vm, v => v.Status, vm => { runs++; label.Text = vm.Status.ToUpperInvariant(); });
        Assert.Equal(1, runs);
        Assert.Equal("READY", label.Text);
        _vm.Status = "loading";
        Assert.Equal(2, runs);
        Assert.Equal("LOADING", label.Text);
    }
}
