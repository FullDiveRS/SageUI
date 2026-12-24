namespace SageUI;

/// <summary>
/// Tabular layout with columns and rows sized as fixed pixels, star (weighted share of leftover
/// space, like XAML) or Auto (fits content). Children join cells via <see cref="Add(Widget, int, int)"/>
/// and the <see cref="Ui.Cell"/> extension.
/// </summary>
public class Grid : Widget
{
    readonly Dictionary<Widget, (int Col, int Row, int ColSpan, int RowSpan)> _cells = [];
    List<ColumnDefinition> _columns = [];
    List<RowDefinition> _rows = [];

    /// <summary>Creates an empty grid.</summary>
    public Grid() { }

    /// <summary>Inner padding around the grid.</summary>
    public Thickness Padding { get; set; } = Thickness.Zero;

    /// <summary>Gap between cells.</summary>
    public double Spacing { get; set; }

    /// <summary>Background fill; null draws nothing.</summary>
    public Color? Background { get; set; }

    /// <summary>Corner radius; -1 uses the theme default.</summary>
    public double CornerRadius { get; set; } = -1;

    /// <summary>Column definitions (read-only view; mutate via <see cref="Columns(string[])"/>).</summary>
    public IReadOnlyList<ColumnDefinition> ColumnDefs => _columns;

    /// <summary>Row definitions (read-only view; mutate via <see cref="Rows(string[])"/>).</summary>
    public IReadOnlyList<RowDefinition> RowDefs => _rows;

    /// <summary>Defines columns from shorthand strings: <c>"*"</c>, <c>"2*"</c>, <c>"120"</c>, <c>"Auto"</c>.</summary>
    public Grid Columns(params string[] definitions)
    {
        _columns = definitions.Select(d => new ColumnDefinition(GridLength.Parse(d))).ToList();
        InvalidateLayout();
        return this;
    }

    /// <summary>Defines columns from grid lengths.</summary>
    public Grid Columns(params GridLength[] definitions)
    {
        _columns = definitions.Select(d => new ColumnDefinition(d)).ToList();
        InvalidateLayout();
        return this;
    }

    /// <summary>Defines rows from shorthand strings.</summary>
    public Grid Rows(params string[] definitions)
    {
        _rows = definitions.Select(d => new RowDefinition(GridLength.Parse(d))).ToList();
        InvalidateLayout();
        return this;
    }

    /// <summary>Defines rows from grid lengths.</summary>
    public Grid Rows(params GridLength[] definitions)
    {
        _rows = definitions.Select(d => new RowDefinition(d)).ToList();
        InvalidateLayout();
        return this;
    }

    /// <summary>Adds a child to a cell and returns the grid for further chaining.</summary>
    public Grid Add(Widget child, int col, int row, int colSpan = 1, int rowSpan = 1)
    {
        _cells[child] = (Math.Max(0, col), Math.Max(0, row), Math.Max(1, colSpan), Math.Max(1, rowSpan));
        AddChildCore(child);
        return this;
    }

    /// <summary>Adds a child previously marked with <see cref="Ui.Cell{T}"/>, or to cell (0,0).</summary>
    public Grid Add(Widget child)
    {
        if (Ui._pendingCell.Remove(child, out var pending))
            _cells[child] = (Math.Max(0, pending.Item1), Math.Max(0, pending.Item2), Math.Max(1, pending.Item3), Math.Max(1, pending.Item4));
        AddChildCore(child);
        return this;
    }

    (int, int, int, int) CellOf(Widget child) =>
        _cells.TryGetValue(child, out var c) ? c : (0, 0, 1, 1);

    (int ColCount, int RowCount) InferGrid()
    {
        int cols = _columns.Count, rows = _rows.Count;
        foreach (var kv in _cells)
        {
            if (!kv.Key.IsVisible) continue;
            cols = Math.Max(cols, kv.Value.Col + kv.Value.ColSpan);
            rows = Math.Max(rows, kv.Value.Row + kv.Value.RowSpan);
        }
        if (cols == 0 && Children.Count > 0) cols = 1;
        if (rows == 0 && Children.Count > 0) rows = 1;
        return (cols, rows);
    }

    // Computes pixel sizes/offsets for columns given available width.
    void SolveLengths(List<ColumnDefinition> defs, List<RowDefinition> rowDefs, double availW, double availH, List<Widget> visible)
    {
        int cols = defs.Count, rows = rowDefs.Count;
        if (cols == 0 && visible.Count > 0) { defs.Add(new ColumnDefinition(GridLength.Auto)); cols = 1; }
        if (rows == 0 && visible.Count > 0) { rowDefs.Add(new RowDefinition(GridLength.Auto)); rows = 1; }

        // Pass 1: measure children to learn auto sizes.
        foreach (var child in visible)
        {
            var (col, row, cs, rs) = CellOf(child);
            child.Measure(new Size(SpanAvail(defs, col, cs), SpanAvailRows(rowDefs, row, rs)));
        }

        double[] sizes = new double[cols];
        for (var i = 0; i < cols; i++)
            sizes[i] = defs[i].Length.Type switch { GridUnitType.Fixed => defs[i].Length.Value, _ => 0 };

        // Auto: max desired width of non-spanning children in that column.
        foreach (var child in visible)
        {
            var (col, _, cs, _) = CellOf(child);
            if (cs != 1 || defs[col].Length.Type != GridUnitType.Auto) continue;
            sizes[col] = Math.Max(sizes[col], child.DesiredSize.Width);
        }

        // Star: distribute leftover width.
        var fixedTotal = sizes.Where((_, i) => defs[i].Length.Type == GridUnitType.Auto).Sum() +
                         defs.Where((d, i) => d.Length.Type == GridUnitType.Fixed).Sum(d => d.Length.Value);
        var starWeight = defs.Where(d => d.Length.Type == GridUnitType.Star).Sum(d => d.Length.Value);
        if (starWeight > 0 && !double.IsPositiveInfinity(availW))
        {
            var starSpace = Math.Max(0, availW - fixedTotal - Spacing * Math.Max(0, cols - 1));
            for (var i = 0; i < cols; i++)
                if (defs[i].Length.Type == GridUnitType.Star)
                    sizes[i] = starSpace * (defs[i].Length.Value / starWeight);
        }
        for (var i = 0; i < cols; i++) { defs[i].ActualSize = sizes[i]; }

        double[] rowSizes = new double[rows];
        for (var i = 0; i < rows; i++)
            rowSizes[i] = rowDefs[i].Length.Type switch { GridUnitType.Fixed => rowDefs[i].Length.Value, _ => 0 };
        foreach (var child in visible)
        {
            var (_, row, _, rs) = CellOf(child);
            if (rs != 1 || rowDefs[row].Length.Type != GridUnitType.Auto) continue;
            rowSizes[row] = Math.Max(rowSizes[row], child.DesiredSize.Height);
        }
        var fixedTotalH = rowSizes.Where((_, i) => rowDefs[i].Length.Type == GridUnitType.Auto).Sum() +
                          rowDefs.Where((d, i) => d.Length.Type == GridUnitType.Fixed).Sum(d => d.Length.Value);
        var starWeightH = rowDefs.Where(d => d.Length.Type == GridUnitType.Star).Sum(d => d.Length.Value);
        if (starWeightH > 0 && !double.IsPositiveInfinity(availH))
        {
            var starSpace = Math.Max(0, availH - fixedTotalH - Spacing * Math.Max(0, rows - 1));
            for (var i = 0; i < rows; i++)
                if (rowDefs[i].Length.Type == GridUnitType.Star)
                    rowSizes[i] = starSpace * (rowDefs[i].Length.Value / starWeightH);
        }
        for (var i = 0; i < rows; i++) { rowDefs[i].ActualSize = rowSizes[i]; }

        // Offsets.
        double x = 0;
        for (var i = 0; i < cols; i++) { defs[i].Offset = x; x += sizes[i] + Spacing; }
        double y = 0;
        for (var i = 0; i < rows; i++) { rowDefs[i].Offset = y; y += rowSizes[i] + Spacing; }
    }

    // Available size for a span of consecutive auto/star lengths (fixed ones contribute their pixels).
    static double SpanAvail(List<ColumnDefinition> defs, int col, int span)
    {
        double total = 0;
        var anyFlexible = false;
        for (var i = col; i < col + span && i < defs.Count; i++)
        {
            if (defs[i].Length.Type == GridUnitType.Fixed) total += defs[i].Length.Value;
            else anyFlexible = true;
        }
        return anyFlexible ? double.PositiveInfinity : total;
    }

    static double SpanAvailRows(List<RowDefinition> defs, int row, int span)
    {
        double total = 0;
        var anyFlexible = false;
        for (var i = row; i < row + span && i < defs.Count; i++)
        {
            if (defs[i].Length.Type == GridUnitType.Fixed) total += defs[i].Length.Value;
            else anyFlexible = true;
        }
        return anyFlexible ? double.PositiveInfinity : total;
    }

    /// <inheritdoc />
    protected override Size CoreMeasure(Size available)
    {
        var slot = available.Deflate(Padding);
        var visible = Children.Where(c => c.IsVisible).ToList();
        var defs = _columns.Count > 0 ? _columns.Select(c => new ColumnDefinition(c.Length)).ToList() : [];
        var rowDefs = _rows.Count > 0 ? _rows.Select(r => new RowDefinition(r.Length)).ToList() : [];
        SolveLengths(defs, rowDefs, slot.Width, slot.Height, visible);
        double w = defs.Sum(c => c.ActualSize), h = rowDefs.Sum(r => r.ActualSize);
        if (defs.Count > 1) w += Spacing * (defs.Count - 1);
        if (rowDefs.Count > 1) h += Spacing * (rowDefs.Count - 1);
        return new Size(w, h).Inflate(Padding);
    }

    /// <inheritdoc />
    protected override void CoreArrange(Rect content)
    {
        var slot = content.Deflate(Padding);
        var visible = Children.Where(c => c.IsVisible).ToList();
        var defs = _columns.Count > 0 ? _columns.Select(c => new ColumnDefinition(c.Length)).ToList() : [];
        var rowDefs = _rows.Count > 0 ? _rows.Select(r => new RowDefinition(r.Length)).ToList() : [];
        SolveLengths(defs, rowDefs, slot.Width, slot.Height, visible);

        // Publish the solved sizes back to the public definition lists (diagnostics/tests).
        for (var i = 0; i < Math.Min(defs.Count, _columns.Count); i++)
        {
            _columns[i].ActualSize = defs[i].ActualSize;
            _columns[i].Offset = defs[i].Offset;
        }
        for (var i = 0; i < Math.Min(rowDefs.Count, _rows.Count); i++)
        {
            _rows[i].ActualSize = rowDefs[i].ActualSize;
            _rows[i].Offset = rowDefs[i].Offset;
        }

        foreach (var child in visible)
        {
            var (col, row, cs, rs) = CellOf(child);
            var x = defs.Count > 0 ? defs[Math.Min(col, defs.Count - 1)].Offset : 0;
            var y = rowDefs.Count > 0 ? rowDefs[Math.Min(row, rowDefs.Count - 1)].Offset : 0;
            double w = 0, h = 0;
            for (var i = col; i < col + cs && i < defs.Count; i++) w += defs[i].ActualSize + (i > col ? Spacing : 0);
            for (var i = row; i < row + rs && i < rowDefs.Count; i++) h += rowDefs[i].ActualSize + (i > row ? Spacing : 0);
            var cell = new Rect(slot.X + x, slot.Y + y, w, h);
            child.Arrange(LayoutAlign.ArrangeChild(child, cell, child.DesiredSize));
        }
    }

    /// <inheritdoc />
    public override void Render(ICanvas canvas, Theme theme)
    {
        if (Background is { } bg)
        {
            var r = CornerRadius < 0 ? theme.CornerRadius : CornerRadius;
            canvas.FillRoundedRect(ContentFrame, r, bg);
        }
        RenderChildren(canvas, theme);
    }
}

/// <summary>Grid cell placement extension.</summary>
public static partial class Ui
{
    /// <summary>Places a widget into a grid cell with optional spans (fluent, before adding to the grid).</summary>
    public static T Cell<T>(this T child, int col, int row, int colSpan = 1, int rowSpan = 1) where T : Widget
    {
        _pendingCell[child] = (col, row, colSpan, rowSpan);
        return child;
    }

    internal static readonly Dictionary<Widget, (int, int, int, int)> _pendingCell = [];
}
