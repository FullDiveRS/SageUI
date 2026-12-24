using System.Runtime.InteropServices;

namespace SageUI.X11;

/// <summary>
/// Decodes X11 event buffers (the raw 192-byte <c>XEvent</c> union) into typed values. All
/// offsets are the standard Xlib LP64 layout; parsing is pure C# so unit tests can feed
/// synthetic events without a display server.
/// </summary>
internal static class X11EventDecoder
{
    // XEvent offsets on LP64: type@0, serial@8, send_event@16, display@24, window@32,
    // time@56, x@64, y@68, x_root@72, y_root@76, state@80, keycode/button@84.
    internal const int OffType = 0;
    internal const int OffWindow = 32;
    internal const int OffTime = 56;
    internal const int OffX = 64;
    internal const int OffY = 68;
    internal const int OffState = 80;
    internal const int OffKeycode = 84;

    internal const int OffExposeX = 40;
    internal const int OffExposeWidth = 48;
    internal const int OffExposeHeight = 52;

    internal const int OffConfigureWidth = 48;
    internal const int OffConfigureHeight = 52;

    internal const int OffClientMessageType = 40;
    internal const int OffClientMessageFormat = 48;
    internal const int OffClientMessageData0 = 56;

    internal const int OffSelectionRequestor = 40;
    internal const int OffSelectionSelection = 48;
    internal const int OffSelectionTarget = 56;
    internal const int OffSelectionProperty = 64;
    internal const int OffSelectionTime = 72;

    /// <summary>The event's type code (X_KeyPress, X_Expose, …).</summary>
    internal static int Type(byte[] e) => BitConverter.ToInt32(e, OffType);

    /// <summary>The window (or requestor/owner) the event was delivered to.</summary>
    internal static ulong Window(byte[] e) => BitConverter.ToUInt64(e, OffWindow);

    internal static int Keycode(byte[] e) => BitConverter.ToInt32(e, OffKeycode);
    internal static uint State(byte[] e) => BitConverter.ToUInt32(e, OffState);
    internal static ulong Time(byte[] e) => BitConverter.ToUInt64(e, OffTime);
    internal static int X(byte[] e) => BitConverter.ToInt32(e, OffX);
    internal static int Y(byte[] e) => BitConverter.ToInt32(e, OffY);

    internal static ulong ClientMessageType(byte[] e) => BitConverter.ToUInt64(e, OffClientMessageType);
    internal static long ClientMessageData0(byte[] e) => BitConverter.ToInt64(e, OffClientMessageData0);

    internal static ulong SelectionRequestor(byte[] e) => BitConverter.ToUInt64(e, OffSelectionRequestor);
    internal static ulong SelectionSelection(byte[] e) => BitConverter.ToUInt64(e, OffSelectionSelection);
    internal static ulong SelectionTarget(byte[] e) => BitConverter.ToUInt64(e, OffSelectionTarget);
    internal static ulong SelectionProperty(byte[] e) => BitConverter.ToUInt64(e, OffSelectionProperty);
    internal static ulong SelectionTime(byte[] e) => BitConverter.ToUInt64(e, OffSelectionTime);

    /// <summary>Maps X11 modifier state bits to <see cref="KeyModifiers"/>.</summary>
    internal static KeyModifiers MapModifiers(uint state)
    {
        var m = KeyModifiers.None;
        if ((state & X11Native.SHIFT_MASK) != 0) m |= KeyModifiers.Shift;
        if ((state & X11Native.CONTROL_MASK) != 0) m |= KeyModifiers.Control;
        if ((state & X11Native.MOD1_MASK) != 0) m |= KeyModifiers.Alt;
        if ((state & X11Native.MOD4_MASK) != 0) m |= KeyModifiers.Meta;
        return m;
    }

    /// <summary>SageUI mouse button from an X11 button detail (1..5; 4/5 are wheel).</summary>
    internal static MouseButton MapButton(int detail) => detail switch
    {
        1 => MouseButton.Left,
        2 => MouseButton.Middle,
        3 => MouseButton.Right,
        4 => MouseButton.X1,
        5 => MouseButton.X2,
        _ => MouseButton.None,
    };

    /// <summary>
    /// Wheel delta from an X11 wheel button: Button 4 (up, away from the user) is +1 like SDL,
    /// Button 5 is -1. Returns null for non-wheel buttons.
    /// </summary>
    internal static double? WheelDelta(int detail) => detail switch
    {
        4 => 1,
        5 => -1,
        _ => null,
    };
}

/// <summary>Maps X11 keysyms to the SageUI <see cref="Key"/> enum (ASCII values + SDL keycode constants).</summary>
internal static class X11Keysym
{
    /// <summary>Maps an X11 keysym to a SageUI key. Latin-1 keysyms (0x20–0xFF) map to their ASCII code with
    /// letters normalized to uppercase, navigation keysyms (0xFF00–0xFFFF) map to the SDL keycode constants.</summary>
    internal static Key Map(ulong keysym)
    {
        if (keysym >= 0x61 && keysym <= 0x7A) return (Key)(keysym - 32); // lowercase letters → uppercase
        if (keysym >= 0x20 && keysym <= 0x7E) return (Key)keysym;        // printable ASCII
        return keysym switch
        {
            X11Native.XK_BACKSPACE => Key.Backspace,
            X11Native.XK_TAB => Key.Tab,
            X11Native.XK_RETURN or X11Native.XK_KP_ENTER => Key.Enter,
            X11Native.XK_ESCAPE => Key.Escape,
            X11Native.XK_DELETE => Key.Delete,
            X11Native.XK_INSERT => Key.Insert,
            X11Native.XK_HOME => Key.Home,
            X11Native.XK_END => Key.End,
            X11Native.XK_PAGE_UP => Key.PageUp,
            X11Native.XK_PAGE_DOWN => Key.PageDown,
            X11Native.XK_RIGHT => Key.Right,
            X11Native.XK_LEFT => Key.Left,
            X11Native.XK_DOWN => Key.Down,
            X11Native.XK_UP => Key.Up,
            X11Native.XK_CAPS_LOCK => Key.CapsLock,
            X11Native.XK_CONTROL_L => Key.ControlLeft,
            X11Native.XK_CONTROL_R => Key.ControlRight,
            X11Native.XK_SHIFT_L => Key.ShiftLeft,
            X11Native.XK_SHIFT_R => Key.ShiftRight,
            X11Native.XK_ALT_L => Key.AltLeft,
            X11Native.XK_ALT_R => Key.AltRight,
            X11Native.XK_META_L => Key.MetaLeft,
            X11Native.XK_META_R => Key.MetaRight,
            >= X11Native.XK_F1 and <= X11Native.XK_F12 => Key.F1 + (long)(keysym - X11Native.XK_F1),
            >= 0xFFB0 and <= 0xFFB9 => (Key)(0x30 + (long)(keysym - 0xFFB0)), // keypad digits
            _ => Key.None,
        };
    }
}
