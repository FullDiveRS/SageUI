using System.Runtime.CompilerServices;
using SageUI;

namespace SageUI.Sdl;

internal static class Bootstrap
{
    // Self-registration: any assembly that touches SageUI.Sdl gets the SDL factories.
    [ModuleInitializer]
    internal static void Init()
    {
        AppDefaults.SdlFactory ??= () => new SdlPlatform();
        AppDefaults.SdlGpuFactory ??= () => new SdlPlatform(enableGpu: true);
    }
}
