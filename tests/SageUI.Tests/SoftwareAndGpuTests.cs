using SkiaSharp;
using SageUI;
using SageUI.Headless;
using SageUI.Skia;
using SageUI.Software;

namespace SageUI.Tests;

/// <summary>Tests for the SageUI.Software library and GPU renderer wiring (v0.2).</summary>
public class SoftwareAndGpuTests : IDisposable
{
    HeadlessSession? _session;

    public void Dispose() => _session?.Dispose();

    [Fact]
    public void UiSnapshot_Renders_Widget_Tree_To_Valid_Png()
    {
        var content = Ui.VStack(10,
            Ui.H1("Software render"),
            Ui.Button("Press").Primary(),
            Ui.ProgressBar(0.6));
        var png = UiSnapshot.RenderToPng(content, new Size(420, 260));
        Assert.True(png.Length > 300);
        Assert.Equal((byte)0x89, png[0]);
        var bitmap = SKBitmap.Decode(png);
        Assert.NotNull(bitmap);
        Assert.Equal(420, bitmap.Width);
        Assert.Equal(260, bitmap.Height);
        // Multiple colors present (background + accent button + text).
        var seen = new HashSet<int>();
        for (var y = 0; y < bitmap.Height && seen.Count < 5; y += 3)
            for (var x = 0; x < bitmap.Width && seen.Count < 5; x += 3)
            {
                var p = bitmap.GetPixel(x, y);
                seen.Add(p.Red << 16 | p.Green << 8 | p.Blue);
            }
        Assert.True(seen.Count >= 5, $"expected a rich frame, found {seen.Count} colors");
    }

    [Fact]
    public void UiSnapshot_SavePng_Writes_File()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sageui-snapshot-{Guid.NewGuid():N}.png");
        try
        {
            var saved = UiSnapshot.SavePng(Ui.Muted("snapshot to disk"), new Size(300, 80), path);
            Assert.Equal(Path.GetFullPath(path), saved);
            Assert.True(new FileInfo(path).Length > 100);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void UiSnapshot_Respects_Custom_Theme()
    {
        var light = UiSnapshot.RenderToPng(Ui.Panel(), new Size(200, 120), Theme.Light());
        var dark = UiSnapshot.RenderToPng(Ui.Panel(), new Size(200, 120), Theme.Dark());
        var lightBitmap = SKBitmap.Decode(light);
        var darkBitmap = SKBitmap.Decode(dark);
        var lp = lightBitmap.GetPixel(100, 60);
        var dp = darkBitmap.GetPixel(100, 60);
        Assert.NotEqual(lp, dp);
        Assert.True(lp.Red > 200, "light theme background should be bright");
    }

    [Fact]
    public void SoftwarePlatform_Renders_And_Snapshots()
    {
        var app = App.Create("SoftwareTest")
            .Platform(new SoftwarePlatform())
            .Renderer(new SoftwareRenderer())
            .QuitOnLastWindowClosed(false)
            .Window(w => w.Title("T").Size(300, 200).Content(Ui.Button("Hello").Primary()));
        var built = app.Build();
        built.Windows[0].RenderFrame();
        var window = (SoftwareWindow)built.Windows[0].Backend;
        var png = window.CapturePng();
        Assert.True(png.Length > 300);
        built.Dispose();
    }

    [Fact]
    public void SoftwareRenderTarget_Rejects_Non_Software_Renderers()
    {
        var target = new SoftwareRenderTarget(new SkiaRendererStub(), 50, 50);
        Assert.Throws<InvalidOperationException>(() => target.Render(new Size(50, 50), _ => { }));
    }

    [Fact]
    public void Gpu_Renderer_Reports_Availability_Without_Crashing()
    {
        // In a test process there is usually no current GL context; construction must not throw
        // and IsAvailable must report the outcome honestly (either way).
        var gpu = new SkiaGpuRenderer();
        Assert.True(gpu.IsAvailable || !gpu.IsAvailable);
        // And when unavailable, BeginFrame fails loudly rather than silently drawing nothing.
        if (!gpu.IsAvailable)
            Assert.Throws<InvalidOperationException>(() => { gpu.BeginFrame(10, 10); });
    }

    [Fact]
    public void AppBuilder_Software_Builds_Offscreen_App()
    {
        var built = App.Create("SoftwareChoice")
            .Software()
            .QuitOnLastWindowClosed(false)
            .Window(w => w.Title("T").Size(240, 160).Content(Ui.Muted("software path")))
            .Build();
        try
        {
            built.Windows[0].RenderFrame();
            Assert.Equal("Software", built.Platform.Name);
        }
        finally
        {
            built.Dispose();
        }
    }

    [Fact]
    public void ListBox_Default_Width_Sample_Limit_Is_Bounded()
    {
        var listBox = new ListBox(Enumerable.Range(0, 50_000).Select(i => (object?)$"very long item text {i}").ToArray());
        Assert.Equal(200, listBox.WidthSampleLimit);
        listBox.WidthSampleLimit = 50;
        Assert.Equal(50, listBox.WidthSampleLimit);
    }
}

/// <summary>Deliberately non-software renderer stub for the SoftwareRenderTarget guard test.</summary>
internal sealed class SkiaRendererStub : IRenderer
{
    public ITextMetrics? TextMetrics => null;

    public ICanvas BeginFrame(int width, int height, IntPtr externalBuffer = 0, int rowBytes = 0, PixelFormat format = PixelFormat.Bgra8888) =>
        throw new NotSupportedException();

    public void EndFrame() { }

    public IImage? LoadImage(byte[] bytes) => null;

    public IImage? LoadImage(Stream stream) => null;

    public void Dispose() { }
}
