using SageUI;

namespace SageUI.Tests;

public class LayoutTests
{
    static (StackPanel Root, List<Widget> Frames) StackOf(Orientation o, params Widget[] children)
    {
        var root = new StackPanel(o, 0, children);
        return (root, [.. children]);
    }

    static void Layout(Widget root, double w = 400, double h = 300)
    {
        root.Measure(new Size(w, h));
        root.Arrange(new Rect(0, 0, w, h));
    }

    [Fact]
    public void VStack_Stacks_Children_Vertically()
    {
        var (root, kids) = StackOf(Orientation.Vertical, new Label("a"), new Label("b"));
        Layout(root, 200, 100);
        Assert.True(kids[0].Frame.Bottom <= kids[1].Frame.Top + 0.01);
        Assert.Equal(0, kids[0].Frame.Y, 1);
        Assert.Equal(kids[0].Frame.Height, kids[1].Frame.Y, 1);
    }

    [Fact]
    public void HStack_Stacks_Children_Horizontally()
    {
        var (root, kids) = StackOf(Orientation.Horizontal, new Label("a"), new Label("b"));
        Layout(root, 200, 100);
        Assert.True(kids[0].Frame.Right <= kids[1].Frame.Left + 0.01);
    }

    [Fact]
    public void Flex_Children_Share_Leftover_Space_Proportionally()
    {
        var a = new Panel().Flex(1);
        var b = new Panel().Flex(3);
        var root = new StackPanel(Orientation.Horizontal, 0, a, b);
        Layout(root, 400, 50);
        Assert.Equal(100, a.Frame.Width, 1);
        Assert.Equal(300, b.Frame.Width, 1);
    }

    [Fact]
    public void Fixed_Width_And_Height_Are_Honored()
    {
        var box = new Panel().Size(120, 40);
        var root = new StackPanel(Orientation.Vertical, 0, box);
        Layout(root, 400, 300);
        Assert.Equal(120, box.Frame.Width, 1);
        Assert.Equal(40, box.Frame.Height, 1);
    }

    [Fact]
    public void Margins_Add_Space_Around_Children()
    {
        var box = new Panel().Width(50).Height(20).Margin(10, 5);
        var root = new StackPanel(Orientation.Vertical, 0, box);
        Layout(root, 400, 300);
        Assert.Equal(70, root.DesiredSize.Width, 1);
        Assert.Equal(30, root.DesiredSize.Height, 1);
        Assert.Equal(10, box.Frame.X, 1);
        Assert.Equal(5, box.Frame.Y, 1);
    }

    [Fact]
    public void Grid_Star_Auto_Fixed_Columns()
    {
        var grid = new Grid().Columns("100", "Auto", "*").Rows("40")
            .Add(new Label("AAA").Cell(1, 0), 1, 0)
            .Add(new Panel().Cell(2, 0), 2, 0);
        Layout(grid, 400, 40);
        var autoSize = grid.ColumnDefs[1].ActualSize;
        Assert.True(autoSize > 20 && autoSize < 60, $"Auto column should fit 'AAA', got {autoSize}");
        Assert.Equal(100, grid.ColumnDefs[0].ActualSize, 1);          // fixed
        Assert.Equal(400 - 100 - autoSize, grid.ColumnDefs[2].ActualSize, 1); // star takes leftover
        Assert.Equal(400, grid.ColumnDefs.Select(c => c.ActualSize).Sum(), 1);
    }

    [Fact]
    public void Grid_Column_Spans_Stretch_Across_Cells()
    {
        var wide = new Panel();
        var grid = new Grid().Columns("*", "*").Rows("*")
            .Add(wide, 0, 0, 2, 1);
        Layout(grid, 400, 100);
        Assert.Equal(400, wide.Frame.Width, 1);
    }

    [Fact]
    public void Grid_Percentage_Columns_Split_Width()
    {
        var left = new Panel();
        var right = new Panel();
        var grid = new Grid().Columns("50%", "50%").Rows("*")
            .Add(left, 0, 0)
            .Add(right, 1, 0);
        Layout(grid, 400, 100);
        Assert.Equal(200, left.Frame.Width, 1);
        Assert.Equal(200, right.Frame.Width, 1);
        Assert.Equal(200, right.Frame.X, 1);
    }

    [Fact]
    public void DockPanel_Docks_Edges_And_Fills_Last()
    {
        var top = new Panel().Height(30);
        var left = new Panel().Width(60);
        var fill = new Panel();
        var root = new DockPanel().Add(top.With(w => w.Dock = Dock.Top))
                                   .Add(left.With(w => w.Dock = Dock.Left))
                                   .Add(fill);
        Layout(root, 400, 300);
        Assert.Equal(new Rect(0, 0, 400, 30), top.Frame);
        Assert.Equal(new Rect(0, 30, 60, 270), left.Frame);
        Assert.Equal(new Rect(60, 30, 340, 270), fill.Frame);
    }

    [Fact]
    public void Panel_Absolute_Positioning_Places_Children()
    {
        var panel = new Panel();
        var child = new Panel().Size(50, 20);
        panel.Add(child, 30, 40);
        Layout(panel, 400, 300);
        Assert.Equal(new Rect(30, 40, 50, 20), child.Frame);
    }

    [Fact]
    public void Alignment_Centers_Child_In_Panel()
    {
        var panel = new Panel();
        var child = new Panel().Size(50, 20);
        panel.Add(child);
        child.HorizontalAlignment = HorizontalAlignment.Center;
        child.VerticalAlignment = VerticalAlignment.Center;
        Layout(panel, 400, 300);
        Assert.Equal(175, child.Frame.X, 1);
        Assert.Equal(140, child.Frame.Y, 1);
    }

    [Fact]
    public void ScrollViewer_Scrolls_Overflowing_Content()
    {
        var content = new Panel().Height(500);
        var scroll = new ScrollViewer(content);
        Layout(scroll, 200, 100);
        Assert.Equal(400, scroll.MaxScrollY, 1);
        scroll.ScrollY = 100;
        Layout(scroll, 200, 100);
        Assert.Equal(-100, content.Frame.Y, 1); // content moves up as we scroll down
        scroll.ScrollY = 99999;
        Layout(scroll, 200, 100);
        Assert.Equal(400, scroll.ScrollY, 1); // clamped to max
    }

    [Fact]
    public void ScrollViewer_Wheel_Scrolls()
    {
        var content = new Panel().Height(500);
        var scroll = new ScrollViewer(content);
        Layout(scroll, 200, 100);
        scroll.OnWheel(new WheelEventArgs(new Point(100, 50), 0, 2));
        Assert.Equal(96, scroll.ScrollY, 1);
    }

    [Fact]
    public void HitTest_Finds_Topmost_Child()
    {
        var panel = new Panel();
        var under = new Panel().At(0, 0).Size(100, 100).Name("under");
        var over = new Panel().At(50, 50).Size(100, 100).Name("over");
        panel.Add(under);
        panel.Add(over);
        Layout(panel, 400, 300);
        Assert.Same(under, panel.HitTest(new Point(10, 10)));
        Assert.Same(over, panel.HitTest(new Point(60, 60)));
        Assert.Null(panel.HitTest(new Point(500, 500)));
    }

    [Fact]
    public void Invisible_Widgets_Take_No_Space_And_Are_Not_Hit()
    {
        var a = new Label("a");
        var b = new Label("b") { IsVisible = false };
        var c = new Label("c");
        var root = new StackPanel(Orientation.Vertical, 0, a, b, c);
        Layout(root, 200, 300);
        Assert.True(a.Frame.Bottom <= c.Frame.Top + 0.01);
        Assert.Equal(Size.Empty, b.DesiredSize);
        // The invisible widget's would-be spot is occupied by c, and b is never returned by hit tests.
        var hit = root.HitTest(b.Frame.TopLeft.Offset(1, 1));
        Assert.NotSame(b, hit); // invisible widgets are never hit
        Assert.Same(c, root.HitTest(c.Frame.Center));
    }

    [Fact]
    public void Stack_Spacing_Separates_Children()
    {
        var root = new StackPanel(Orientation.Vertical, 12, new Label("a"), new Label("b"), new Label("c"));
        Layout(root, 200, 300);
        Assert.Equal(12, root.Children[1].Frame.Y - root.Children[0].Frame.Bottom, 1);
        Assert.Equal(12, root.Children[2].Frame.Y - root.Children[1].Frame.Bottom, 1);
    }
}
