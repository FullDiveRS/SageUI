using System.Runtime.CompilerServices;
using SageUI;

namespace SageUI.Skia;

internal static class Bootstrap
{
    // Self-registration: any assembly that touches SageUI.Skia gets default renderers.
    [ModuleInitializer]
    internal static void Init()
    {
        AppDefaults.RendererFactory ??= () => new SkiaRenderer();
        AppDefaults.GpuRendererFactory ??= () => new SkiaGpuRenderer();
    }
}
