using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq.Expressions;
using System.Reflection;

namespace SageUI;

/// <summary>
/// MVVM data binding for SageUI widgets. View models implement
/// <see cref="INotifyPropertyChanged"/>; collections use <see cref="ObservableCollection{T}"/>.
/// <para>
/// <example>
/// <code>
/// var vm = new SettingsViewModel();
/// nameBox.BindText(vm, v => v.FullName, twoWay: true);
/// saveButton.BindEnabled(vm, v => v.CanSave);
/// list.BindItems(vm.Contacts).BindSelection(vm, v => v.SelectedContact);
/// </code>
/// </example>
/// </para>
/// </summary>
public static class Bindings
{
    // ── VM plumbing ──────────────────────────────────────────────────────────

    static PropertyInfo PropertyOf<TVm, T>(Expression<Func<TVm, T>> expression)
    {
        var body = expression.Body;
        while (body is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } u)
            body = u.Operand;
        if (body is not MemberExpression { Member: PropertyInfo prop })
            throw new ArgumentException("Binding expressions must select a property, e.g. vm => vm.Name.");
        return prop;
    }

    static IDisposable Subscribe<TVm>(TVm vm, string propertyName, Action apply)
    {
        if (vm is INotifyPropertyChanged inpc)
        {
            void Handler(object? s, PropertyChangedEventArgs e)
            {
                if (e.PropertyName is null || e.PropertyName == propertyName || e.PropertyName.Length == 0) apply();
            }
            inpc.PropertyChanged += Handler;
            return new Unsubscriber(() => inpc.PropertyChanged -= Handler);
        }
        return new Unsubscriber(() => { });
    }

    sealed class Unsubscriber(Action dispose) : IDisposable
    {
        public void Dispose() => dispose();
    }

    static Func<TVm, object?> CompileGetter<TVm, T>(Expression<Func<TVm, T>> expression)
    {
        var compiled = expression.Compile();
        return vm => (object?)compiled(vm);
    }

    // ── Widget value subscriptions ───────────────────────────────────────────

    // Text → VM (one-way)
    /// <summary>Binds a label's text to a view-model property (one-way, VM → UI).</summary>
    public static void BindText<TVm>(this Label label, TVm vm, Expression<Func<TVm, object?>> property)
    {
        var prop = PropertyOf(property);
        var get = CompileGetter(property);
        void Apply() { label.Text = get(vm)?.ToString() ?? ""; }
        Subscribe(vm, prop.Name, Apply);
        Apply();
    }

    /// <summary>Binds a button caption to a view-model property (one-way).</summary>
    public static void BindText<TVm>(this Button button, TVm vm, Expression<Func<TVm, object?>> property)
    {
        var prop = PropertyOf(property);
        var get = CompileGetter(property);
        void Apply() { button.Text = get(vm)?.ToString() ?? ""; }
        Subscribe(vm, prop.Name, Apply);
        Apply();
    }

    /// <summary>Binds a text box's text to a string property. With <paramref name="twoWay"/>, edits flow back to the VM.</summary>
    public static void BindText<TVm>(this TextBox textBox, TVm vm, Expression<Func<TVm, object?>> property, bool twoWay = false)
    {
        var prop = PropertyOf(property);
        var get = CompileGetter(property);
        var applying = false;
        void Apply()
        {
            applying = true;
            textBox.Text = get(vm)?.ToString() ?? "";
            applying = false;
        }
        Subscribe(vm, prop.Name, Apply);
        if (twoWay)
        {
            textBox.TextChanged += (_, text) =>
            {
                if (applying) return;
                var converted = ConvertValue(prop.PropertyType, text);
                if (!Equals(prop.GetValue(vm), converted))
                    prop.SetValue(vm, converted);
            };
        }
        Apply();
    }

    static object? ConvertValue(Type target, object? value)
    {
        if (value == null) return null;
        var t = Nullable.GetUnderlyingType(target) ?? target;
        if (t.IsInstanceOfType(value)) return value;
        return Convert.ChangeType(value, t);
    }

    // Checked
    /// <summary>Binds a check box to a bool property (two-way by default).</summary>
    public static void BindChecked<TVm>(this CheckBox checkBox, TVm vm, Expression<Func<TVm, bool>> property, bool twoWay = true)
    {
        var prop = PropertyOf(property);
        var get = property.Compile();
        var applying = false;
        void Apply()
        {
            applying = true;
            checkBox.IsChecked = get(vm);
            applying = false;
        }
        Subscribe(vm, prop.Name, Apply);
        if (twoWay)
        {
            checkBox.CheckedChanged += (_, v) =>
            {
                if (!applying && !Equals(prop.GetValue(vm), v)) prop.SetValue(vm, v);
            };
        }
        Apply();
    }

    /// <summary>Binds a switch to a bool property (two-way by default).</summary>
    public static void BindChecked<TVm>(this Switch @switch, TVm vm, Expression<Func<TVm, bool>> property, bool twoWay = true)
    {
        var prop = PropertyOf(property);
        var get = property.Compile();
        var applying = false;
        void Apply()
        {
            applying = true;
            @switch.IsChecked = get(vm);
            applying = false;
        }
        Subscribe(vm, prop.Name, Apply);
        if (twoWay)
        {
            @switch.CheckedChanged += (_, v) =>
            {
                if (!applying && !Equals(prop.GetValue(vm), v)) prop.SetValue(vm, v);
            };
        }
        Apply();
    }

    // Value (slider / progress)
    /// <summary>Binds a slider to a double property (two-way by default).</summary>
    public static void BindValue<TVm>(this Slider slider, TVm vm, Expression<Func<TVm, double>> property, bool twoWay = true)
    {
        var prop = PropertyOf(property);
        var get = property.Compile();
        var applying = false;
        void Apply()
        {
            applying = true;
            slider.Value = get(vm);
            applying = false;
        }
        Subscribe(vm, prop.Name, Apply);
        if (twoWay)
        {
            slider.ValueChanged += (_, v) =>
            {
                if (!applying && !Equals(prop.GetValue(vm), v)) prop.SetValue(vm, v);
            };
        }
        Apply();
    }

    /// <summary>Binds a progress bar to a 0..1 double property (one-way).</summary>
    public static void BindValue<TVm>(this ProgressBar progressBar, TVm vm, Expression<Func<TVm, double>> property)
    {
        var prop = PropertyOf(property);
        var get = property.Compile();
        void Apply() => progressBar.Value = get(vm);
        Subscribe(vm, prop.Name, Apply);
        Apply();
    }

    // Enabled / Visible
    /// <summary>Binds IsEnabled to a bool property (optionally inverted).</summary>
    public static void BindEnabled<TVm>(this Widget widget, TVm vm, Expression<Func<TVm, bool>> property, bool invert = false)
    {
        var prop = PropertyOf(property);
        var get = property.Compile();
        void Apply() => widget.IsEnabled = invert ? !get(vm) : get(vm);
        Subscribe(vm, prop.Name, Apply);
        Apply();
    }

    /// <summary>Binds IsVisible to a bool property (optionally inverted).</summary>
    public static void BindVisible<TVm>(this Widget widget, TVm vm, Expression<Func<TVm, bool>> property, bool invert = false)
    {
        var prop = PropertyOf(property);
        var get = property.Compile();
        void Apply() => widget.IsVisible = invert ? !get(vm) : get(vm);
        Subscribe(vm, prop.Name, Apply);
        Apply();
    }

    // Lists
    /// <summary>Binds a list box to an observable collection (auto add/remove/refresh).</summary>
    public static ListBox BindItems<TItem>(this ListBox listBox, ObservableCollection<TItem> items, Func<TItem, string>? display = null)
    {
        if (display != null) listBox.DisplayText = item => display((TItem)item!);
        listBox.Items = items.Cast<object?>().ToList();
        items.CollectionChanged += (_, __) =>
        {
            listBox.Items = items.Cast<object?>().ToList();
        };
        return listBox;
    }

    /// <summary>Binds the list box selection to a view-model item property (two-way by default).</summary>
    public static ListBox BindSelection<TVm, TItem>(this ListBox listBox, TVm vm, Expression<Func<TVm, TItem?>> property, bool twoWay = true)
        where TItem : class
    {
        var prop = PropertyOf(property);
        var get = property.Compile();
        var applying = false;
        void Apply()
        {
            var target = get(vm);
            var idx = -1;
            for (var i = 0; i < listBox.Items.Count; i++)
                if (ReferenceEquals(listBox.Items[i], target)) { idx = i; break; }
            applying = true;
            listBox.SelectedIndex = idx;
            applying = false;
        }
        Subscribe(vm, prop.Name, Apply);
        if (twoWay)
        {
            listBox.SelectionChanged += (_, i) =>
            {
                if (applying) return;
                var item = i >= 0 ? listBox.Items[i] : null;
                if (!ReferenceEquals(prop.GetValue(vm), item))
                    prop.SetValue(vm, item);
            };
        }
        Apply();
        return listBox;
    }

    /// <summary>Binds a combo box to an observable collection.</summary>
    public static ComboBox BindItems<TItem>(this ComboBox comboBox, ObservableCollection<TItem> items, Func<TItem, string>? display = null)
    {
        if (display != null) comboBox.DisplayText = item => display((TItem)item!);
        comboBox.Items = items.Cast<object?>().ToList();
        items.CollectionChanged += (_, __) => comboBox.Items = items.Cast<object?>().ToList();
        return comboBox;
    }

    /// <summary>Binds the combo box selection index to an int property (two-way by default).</summary>
    public static ComboBox BindSelection<TVm>(this ComboBox comboBox, TVm vm, Expression<Func<TVm, int>> property, bool twoWay = true)
    {
        var prop = PropertyOf(property);
        var get = property.Compile();
        var applying = false;
        void Apply()
        {
            applying = true;
            comboBox.SelectedIndex = get(vm);
            applying = false;
        }
        Subscribe(vm, prop.Name, Apply);
        if (twoWay)
        {
            comboBox.SelectionChanged += (_, i) =>
            {
                if (!applying && !Equals(prop.GetValue(vm), i)) prop.SetValue(vm, i);
            };
        }
        Apply();
        return comboBox;
    }

    // Escape hatch
    /// <summary>Generic binding: applies immediately, then re-runs <paramref name="apply"/> whenever the property changes.</summary>
    public static void Bind<TVm>(this Widget widget, TVm vm, Expression<Func<TVm, object?>> property, Action<TVm> apply)
    {
        var prop = PropertyOf(property);
        Subscribe(vm, prop.Name, () => apply(vm));
        apply(vm);
    }
}
