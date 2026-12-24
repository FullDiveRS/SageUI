using SageUI;

namespace SageUI.Tests;

public class GeometryTests
{
    [Fact]
    public void Rect_Contains_And_Intersect_Work()
    {
        var r = new Rect(0, 0, 100, 100);
        Assert.True(r.Contains(new Point(50, 50)));
        Assert.False(r.Contains(new Point(100, 50)));
        var a = new Rect(0, 0, 50, 50);
        var b = new Rect(25, 25, 50, 50);
        Assert.Equal(new Rect(25, 25, 25, 25), a.Intersect(b));
        Assert.Equal(new Rect(0, 0, 75, 75), a.Union(b));
        Assert.False(a.Intersects(new Rect(100, 100, 10, 10)));
    }

    [Fact]
    public void Rect_Deflate_Never_Negative()
    {
        var r = new Rect(0, 0, 10, 10).Deflate(Thickness.All(30));
        Assert.Equal(0, r.Width);
        Assert.Equal(0, r.Height);
    }

    [Fact]
    public void Size_InflateDeflate_RoundTrip()
    {
        var s = new Size(100, 50);
        var t = Thickness.Hv(10, 6);
        Assert.Equal(new Size(120, 62), s.Inflate(t));
        Assert.Equal(s, s.Inflate(t).Deflate(t));
    }

    [Fact]
    public void GridLength_Parses_All_Forms()
    {
        Assert.Equal(GridLength.Star(1), GridLength.Parse("*"));
        Assert.Equal(GridLength.Star(2), GridLength.Parse("2*"));
        Assert.Equal(GridLength.Star(0.55), GridLength.Parse("55%"));
        Assert.Equal(GridLength.Fixed(120), GridLength.Parse("120"));
        Assert.Equal(GridLength.Auto, GridLength.Parse("Auto"));
    }

    [Fact]
    public void Color_Hex_And_Lerp()
    {
        Assert.Equal(new Color(255, 0, 0), Color.FromHex("#FF0000"));
        Assert.Equal(new Color(255, 0, 0, 128), Color.FromHex("#80FF0000"));
        Assert.Equal(Color.FromHex("#ABC"), Color.FromHex("#AABBCC"));
        var mid = Color.Black.Lerp(Color.White, 0.5);
        Assert.Equal((byte)128, mid.R);
        Assert.Equal(255, Color.FromHsl(0, 1, 0.5).R);
    }

    [Fact]
    public void Point_And_Size_ToString_Are_Stable()
    {
        Assert.Equal("(1.5, 2)", new Point(1.5, 2).ToString());
        Assert.Equal("3×4", new Size(3, 4).ToString());
    }
}
