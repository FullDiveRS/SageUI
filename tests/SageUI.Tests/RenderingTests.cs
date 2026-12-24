using SkiaSharp;
using SageUI;
using SageUI.Headless;

namespace SageUI.Tests;

public class RenderingTests : IDisposable
{
    HeadlessSession? _session;

    HeadlessSession Create(Widget content, Theme? theme = null)
    {
        _session?.Dispose();
        _session = HeadlessTestSession.CreateFromContent(content, theme: theme);
        return _session;
    }

    public void Dispose() => _session?.Dispose();

    [Fact]
    public void Snapshot_Is_Valid_NonBlank_Png()
    {
        var s = Create(Ui.VStack(
            Ui.H1("Snapshot"),
            Ui.Button("Press").Primary(),
            Ui.TextField("text")));
        var png = s.SnapshotPng();
        Assert.True(png.Length > 8);
        Assert.Equal((byte)0x89, png[0]);
        Assert.Equal((byte)'P', png[1]);
        var bitmap = SKBitmap.Decode(png);
        Assert.NotNull(bitmap);
        Assert.Equal(800, bitmap.Width);
        Assert.Equal(600, bitmap.Height);
        // The frame must contain several distinct colors (background, surfaces, text).
        var seen = new HashSet<int>();
        for (var y = 0; y < bitmap.Height && seen.Count < 5; y += 3)
            for (var x = 0; x < bitmap.Width && seen.Count < 5; x += 3)
            {
                var p = bitmap.GetPixel(x, y);
                seen.Add(p.Red << 16 | p.Green << 8 | p.Blue);
            }
        Assert.True(seen.Count >= 5, $"frame should contain multiple colors, found {seen.Count}");
    }

    [Fact]
    public void Primary_Button_Paints_Accent_Color_At_Center()
    {
        var button = new Button("").Primary(); // no caption, so the center pixel is pure fill
        var s = Create(Ui.VStack(button));
        var c = button.Frame.Center;
        var png = s.SnapshotPng();
        var bitmap = SKBitmap.Decode(png);
        var pixel = bitmap.GetPixel((int)c.X, (int)c.Y);
        var accent = new Theme().Accent;
        Assert.True(Math.Abs(pixel.Red - accent.R) < 6 && Math.Abs(pixel.Green - accent.G) < 6 && Math.Abs(pixel.Blue - accent.B) < 6,
            $"expected accent {accent}, got {pixel}");
    }

    [Fact]
    public void Theme_Switch_Changes_Background_Pixel()
    {
        var s = Create(Ui.Panel());
        var dark = s.SnapshotPng();
        var darkBitmap = SKBitmap.Decode(dark);
        var darkBg = darkBitmap.GetPixel(790, 590);

        s.App.Theme = Theme.Light();
        s.RunFrames(2);
        var light = s.SnapshotPng();
        var lightBitmap = SKBitmap.Decode(light);
        var lightBg = lightBitmap.GetPixel(790, 590);

        Assert.True(Math.Abs(darkBg.Red - lightBg.Red) + Math.Abs(darkBg.Green - lightBg.Green) > 60,
            $"themes should differ: {darkBg} vs {lightBg}");
    }

    [Fact]
    public void Cjk_Text_Renders_NonBlank_When_Fallback_Font_Exists()
    {
        var label = new Label("你好 SageUI") { FontSize = 20 };
        var s = Create(Ui.VStack(label));
        var png = s.SnapshotPng();
        var bitmap = SKBitmap.Decode(png);
        var f = label.Frame;
        // Count distinct-ish pixels inside the label frame.
        int dark = 0;
        for (var y = (int)f.Top; y < f.Bottom; y++)
        for (var x = (int)f.Left; x < f.Left + 120; x++)
        {
            var p = bitmap.GetPixel(x, y);
            if (p.Red > 100) dark++;
        }
        var hasCjkFont = SKFontManager.Default.MatchCharacter('你') != null;
        if (hasCjkFont)
            Assert.True(dark > 20, $"expected CJK glyph pixels, found {dark}");
        // No CJK font installed: skip the assertion (glyph fallback is environment-dependent).
    }

    [Fact]
    public void Label_Wraps_At_Arranged_Width()
    {
        var label = new Label("This long sentence should wrap onto several lines when the label is narrow.").Wrap();
        var s = Create(Ui.VStack(label.With(l => l.Width = 200)));
        var png = s.SnapshotPng();
        var bitmap = SKBitmap.Decode(png);
        var f = label.Frame;
        // Text pixels appear in at least two vertical bands (multiple lines).
        var rowsWithText = 0;
        for (var y = (int)f.Top; y < Math.Min(f.Bottom, 600); y++)
        {
            var hasText = false;
            for (var x = (int)f.Left; x < f.Right - 2 && !hasText; x++)
                if (bitmap.GetPixel(x, y).Red > 100) hasText = true;
            if (hasText) rowsWithText++;
        }
        Assert.True(rowsWithText > 20, $"wrapped label should span multiple rows, got {rowsWithText}");
    }

    [Fact]
    public void ImageWidget_Decodes_Png_Bytes()
    {
        // Build a small red PNG with Skia, then feed it through the widget.
        var source = new SKBitmap(32, 16);
        source.Erase(new SKColor(200, 40, 40));
        using var img = SKImage.FromBitmap(source);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        var imageWidget = new Image(data.ToArray());
        var s = Create(Ui.VStack(imageWidget));
        var png = s.SnapshotPng();
        var bitmap = SKBitmap.Decode(png);
        var c = imageWidget.Frame.Center;
        var pixel = bitmap.GetPixel((int)c.X, (int)c.Y);
        Assert.True(pixel.Red > 150 && pixel.Green < 90, $"expected red image pixel, got {pixel}");
    }
}
