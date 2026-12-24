using System.Runtime.CompilerServices;
using SageUI;

namespace SageUI.X11;

internal static class Bootstrap
{
    // Self-registration: any assembly that touches SageUI.X11 gets the X11 factories.
    [ModuleInitializer]
    internal static void Init()
    {
        AppDefaults.X11Factory ??= () => new X11Platform();
        AppDefaults.X11GpuFactory ??= () => new X11Platform(enableGpu: true);
    }
}
