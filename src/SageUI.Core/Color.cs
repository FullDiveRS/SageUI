using System.Globalization;

namespace SageUI;

/// <summary>An 8-bit RGBA color. Fully opaque unless stated otherwise.</summary>
public readonly record struct Color(byte R, byte G, byte B, byte A = 255)
{
    /// <summary>Parses a color from hex text: <c>#RGB</c>, <c>#RRGGBB</c> or <c>#AARRGGBB</c> (leading <c>#</c> optional).</summary>
    public static Color FromHex(string hex)
    {
        hex = hex.Trim().TrimStart('#');
        if (hex.Length == 3)
            hex = $"{hex[0]}{hex[0]}{hex[1]}{hex[1]}{hex[2]}{hex[2]}";
        if (hex.Length == 6)
            hex = $"FF{hex}";
        if (hex.Length != 8)
            throw new FormatException($"'{hex}' is not a valid hex color (expected RRGGBB or AARRGGBB).");
        var a = byte.Parse(hex[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var r = byte.Parse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var g = byte.Parse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var b = byte.Parse(hex.Substring(6, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new Color(r, g, b, a);
    }

    /// <summary>Builds an opaque color from 0-255 components.</summary>
    public static Color Rgb(int r, int g, int b) => new(Clamp(r), Clamp(g), Clamp(b));

    /// <summary>Builds a color from 0-255 components including alpha.</summary>
    public static Color Rgba(int r, int g, int b, int a) => new(Clamp(r), Clamp(g), Clamp(b), Clamp(a));

    static byte Clamp(int v) => (byte)Math.Clamp(v, 0, 255);

    /// <summary>Returns the same color with a new alpha channel (0-255).</summary>
    public Color WithAlpha(byte alpha) => new(R, G, B, alpha);

    /// <summary>Returns the same color with a new alpha given as 0..1.</summary>
    public Color WithAlphaF(double alpha) => WithAlpha((byte)(Math.Clamp(alpha, 0, 1) * 255));

    /// <summary>Linearly blends toward the target color; <paramref name="t"/> of 0 returns this color, 1 the target.</summary>
    public Color Lerp(Color target, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return new Color(
            (byte)Math.Round(R + (target.R - R) * t),
            (byte)Math.Round(G + (target.G - G) * t),
            (byte)Math.Round(B + (target.B - B) * t),
            (byte)Math.Round(A + (target.A - A) * t));
    }

    /// <summary>Scales the RGB channels down by the given 0..1 amount (darkens).</summary>
    public Color Darken(double amount) => Lerp(Black, Math.Clamp(amount, 0, 1));

    /// <summary>Blends the RGB channels toward white by the given 0..1 amount (lightens).</summary>
    public Color Lighten(double amount) => Lerp(White, Math.Clamp(amount, 0, 1));

    /// <summary>Converts to HSL; H in 0..360, S and L in 0..1.</summary>
    public (double H, double S, double L) ToHsl()
    {
        double r = R / 255d, g = G / 255d, b = B / 255d;
        var max = Math.Max(r, Math.Max(g, b)); var min = Math.Min(r, Math.Min(g, b));
        var l = (max + min) / 2;
        if (Math.Abs(max - min) < 1e-9) return (0, 0, l);
        var d = max - min;
        var s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
        double h;
        if (max == r) h = (g - b) / d + (g < b ? 6 : 0);
        else if (max == g) h = (b - r) / d + 2;
        else h = (r - g) / d + 4;
        return (h * 60, s, l);
    }

    /// <summary>Builds a color from HSL; H in 0..360, S and L in 0..1.</summary>
    public static Color FromHsl(double h, double s, double l, byte alpha = 255)
    {
        h = ((h % 360) + 360) % 360;
        s = Math.Clamp(s, 0, 1); l = Math.Clamp(l, 0, 1);
        var c = (1 - Math.Abs(2 * l - 1)) * s;
        var x = c * (1 - Math.Abs((h / 60) % 2 - 1));
        var m = l - c / 2;
        var (r, g, b) = h switch
        {
            < 60 => (c, x, 0.0),
            < 120 => (x, c, 0.0),
            < 180 => (0.0, c, x),
            < 240 => (0.0, x, c),
            < 300 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };
        return new Color((byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((b + m) * 255), alpha);
    }

    /// <inheritdoc />
    public override string ToString() => $"#{A:X2}{R:X2}{G:X2}{B:X2}";

    /// <summary>Fully transparent black.</summary>
    public static Color Transparent => default;
    /// <summary>White (#FFFFFF).</summary>
    public static Color White => new(255, 255, 255);
    /// <summary>Black (#000000).</summary>
    public static Color Black => new(0, 0, 0);
    /// <summary>Red (#E5484D).</summary>
    public static Color Red => new(229, 72, 77);
    /// <summary>Green (#30A46C).</summary>
    public static Color Green => new(48, 164, 108);
    /// <summary>Blue (#3B82F6).</summary>
    public static Color Blue => new(59, 130, 246);
    /// <summary>Yellow (#F5A524).</summary>
    public static Color Yellow => new(245, 165, 36);
    /// <summary>Orange (#F97316).</summary>
    public static Color Orange => new(249, 115, 22);
    /// <summary>Purple (#8B5CF6).</summary>
    public static Color Purple => new(139, 92, 246);
    /// <summary>Neutral gray (#808080).</summary>
    public static Color Gray => new(128, 128, 128);
}
