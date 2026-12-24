using System.Runtime.CompilerServices;
using SageUI;

namespace SageUI.Software;

internal static class Bootstrap
{
    // Self-registration: any assembly that touches SageUI.Software gets the software factories.
    [ModuleInitializer]
    internal static void Init()
    {
        AppDefaults.SoftwarePlatformFactory ??= () => new SoftwarePlatform();
        AppDefaults.SoftwareRendererFactory ??= () => new SoftwareRenderer();
    }
}
