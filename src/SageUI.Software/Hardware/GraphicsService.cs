using System.Runtime.InteropServices;

namespace SageUI.Software.Hardware;

/// <summary>One connected display/monitor.</summary>
public sealed record DisplayInfo
{
    /// <summary>Display name as reported by the OS (often the monitor model).</summary>
    public required string Name { get; init; }
    /// <summary>Bounds in desktop pixels (origin is the desktop top-left).</summary>
    public required Rect Bounds { get; init; }
    /// <summary>Content scale reported by the OS (1.0 = 100%); multiply by 96 for an approximate DPI.</summary>
    public double ContentScale { get; init; }
    /// <summary>Approximate dots per inch (96 × <see cref="ContentScale"/>); SDL3 exposes scale rather than physical DPI.</summary>
    public double Dpi => 96 * ContentScale;
    /// <summary>True when this is the primary display (origin 0,0).</summary>
    public bool IsPrimary => Bounds.X == 0 && Bounds.Y == 0;
}

/// <summary>Identity of the GPU / OpenGL driver driving this machine.</summary>
public sealed record GpuInfo
{
    /// <summary>Vendor string from the GL driver (e.g. "Mesa project", "NVIDIA Corporation").</summary>
    public required string Vendor { get; init; }
    /// <summary>Renderer string (e.g. "llvmpipe (LLVM 15.0.7, 256 bits)" for software GL).</summary>
    public required string Renderer { get; init; }
    /// <summary>OpenGL version string.</summary>
    public required string Version { get; init; }
    /// <summary>True when the renderer is a software rasterizer (llvmpipe/swrast).</summary>
    public bool IsSoftware =>
        Renderer.Contains("llvmpipe", StringComparison.OrdinalIgnoreCase) ||
        Renderer.Contains("swrast", StringComparison.OrdinalIgnoreCase) ||
        Renderer.Contains("softpipe", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Direct graphics-device access: enumerates displays (name, bounds, content scale) and
/// identifies the GPU through a real OpenGL context. Works alongside SageUI's own rendering
/// backends.
/// </summary>
public sealed class GraphicsService
{
    /// <summary>Enumerates all connected displays. Empty when no display server is available.</summary>
    public IReadOnlyList<DisplayInfo> EnumerateDisplays()
    {
        Hardware.RequireSubsystem(HardwareSubsystems.Video, "display enumeration");
        var ids = SdlHardwareNative.ReadDisplayIds(SdlHardwareNative.SDL_GetDisplays(out var count), count);
        var result = new List<DisplayInfo>(ids.Count);
        foreach (var id in ids)
        {
            var namePtr = SdlHardwareNative.SDL_GetDisplayName(id);
            var hasBounds = SdlHardwareNative.SDL_GetDisplayBounds(id, out var bounds);
            var scale = SdlHardwareNative.SDL_GetDisplayContentScale(id);
            if (scale <= 0) scale = 1.0f;
            result.Add(new DisplayInfo
            {
                Name = namePtr != IntPtr.Zero ? Marshal.PtrToStringUTF8(namePtr) : $"Display {id}",
                Bounds = hasBounds ? new Rect(bounds.X, bounds.Y, bounds.W, bounds.H) : default,
                ContentScale = scale,
            });
        }
        return result;
    }

    /// <summary>
    /// Identifies the GPU by creating a hidden OpenGL context and reading the driver identity
    /// strings. Returns null when no display server or no GL stack is available (e.g. headless
    /// machines without a display). This is real device access, not cached metadata.
    /// </summary>
    public GpuInfo? QueryGpu()
    {
        Hardware.RequireSubsystem(HardwareSubsystems.Video, "GPU identification");
        var strings = SdlHardwareNative.QueryGlStrings();
        if (strings == null) return null;
        return new GpuInfo { Vendor = strings.Value.Vendor, Renderer = strings.Value.Renderer, Version = strings.Value.Version };
    }

    /// <summary>True when at least one display is connected and usable.</summary>
    public bool HasDisplay
    {
        get
        {
            if (Hardware.IsAvailable && (Hardware.Initialized & HardwareSubsystems.Video) != 0)
            {
                SdlHardwareNative.SDL_GetDisplays(out var count);
                return count > 0;
            }
            return false;
        }
    }
}
