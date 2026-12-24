namespace SageUI;

/// <summary>
/// Keyboard keys. Printable character keys use their ASCII code; special keys use the SDL
/// keycode constants, so <see cref="SageUI.Sdl.SdlPlatform"/> can map keys 1:1.
/// </summary>
public enum Key : long
{
    None = 0,
    Enter = 13,
    Tab = 9,
    Backspace = 8,
    Escape = 27,
    Space = 32,
    Exclaim = 33,
    QuoteDouble = 34,
    Hash = 35,
    Dollar = 36,
    Percent = 37,
    Ampersand = 38,
    Apostrophe = 39,
    ParenLeft = 40,
    ParenRight = 41,
    Asterisk = 42,
    Plus = 43,
    Comma = 44,
    Minus = 45,
    Period = 46,
    Slash = 47,
    D0 = 48, D1 = 49, D2 = 50, D3 = 51, D4 = 52, D5 = 53, D6 = 54, D7 = 55, D8 = 56, D9 = 57,
    Colon = 58,
    Semicolon = 59,
    Less = 60,
    Equal = 61,
    Greater = 62,
    Question = 63,
    At = 64,
    A = 65, B = 66, C = 67, D = 68, E = 69, F = 70, G = 71, H = 72, I = 73, J = 74, K = 75,
    L = 76, M = 77, N = 78, O = 79, P = 80, Q = 81, R = 82, S = 83, T = 84, U = 85, V = 86,
    W = 87, X = 88, Y = 89, Z = 90,
    BracketLeft = 91,
    Backslash = 92,
    BracketRight = 93,
    Caret = 94,
    Underscore = 95,
    Grave = 96,
    Delete = 127,
    Insert = 0x40000049,
    Home = 0x4000004A,
    PageUp = 0x4000004B,
    End = 0x4000004D,
    PageDown = 0x4000004E,
    Right = 0x4000004F,
    Left = 0x40000050,
    Down = 0x40000051,
    Up = 0x40000052,
    CapsLock = 0x40000039,
    F1 = 0x4000003A, F2 = 0x4000003B, F3 = 0x4000003C, F4 = 0x4000003D,
    F5 = 0x4000003E, F6 = 0x4000003F, F7 = 0x40000040, F8 = 0x40000041,
    F9 = 0x40000042, F10 = 0x40000043, F11 = 0x40000044, F12 = 0x40000045,
    ControlLeft = 0x400000E0,
    ShiftLeft = 0x400000E1,
    AltLeft = 0x400000E2,
    MetaLeft = 0x400000E3,
    ControlRight = 0x400000E4,
    ShiftRight = 0x400000E5,
    AltRight = 0x400000E6,
    MetaRight = 0x400000E7,
}

/// <summary>Modifier keys held during an input event.</summary>
[Flags]
public enum KeyModifiers
{
    None = 0,
    Shift = 1,
    Control = 2,
    Alt = 4,
    Meta = 8,
}

/// <summary>A keyboard key press or release.</summary>
public sealed class KeyEvent
{
    /// <summary>Creates a key event.</summary>
    public KeyEvent(Key key, KeyModifiers modifiers = KeyModifiers.None, string text = "", bool repeat = false)
    {
        Key = key;
        Modifiers = modifiers;
        Text = text;
        Repeat = repeat;
    }

    /// <summary>The key involved.</summary>
    public Key Key { get; }

    /// <summary>Modifier keys held while the event occurred.</summary>
    public KeyModifiers Modifiers { get; }

    /// <summary>The character(s) the key press produced, when applicable.</summary>
    public string Text { get; }

    /// <summary>True when this is an auto-repeat of a held key.</summary>
    public bool Repeat { get; }

    /// <summary>Set to true by a handler that consumed the event and stops it from bubbling further.</summary>
    public bool Handled { get; set; }

    /// <summary>True when Control (or Cmd) is held.</summary>
    public bool HasControl => (Modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;

    /// <summary>True when Shift is held.</summary>
    public bool HasShift => (Modifiers & KeyModifiers.Shift) != 0;

    /// <summary>True when Alt is held.</summary>
    public bool HasAlt => (Modifiers & KeyModifiers.Alt) != 0;
}

/// <summary>Mouse buttons.</summary>
public enum MouseButton
{
    None = 0,
    Left = 1,
    Middle = 2,
    Right = 3,
    X1 = 4,
    X2 = 5,
}

/// <summary>A mouse button press or release at a position inside the widget tree.</summary>
public sealed class MouseEvent
{
    /// <summary>Creates a mouse event.</summary>
    public MouseEvent(Point position, MouseButton button, KeyModifiers modifiers = KeyModifiers.None)
    {
        Position = position;
        Button = button;
        Modifiers = modifiers;
    }

    /// <summary>Position in window coordinates.</summary>
    public Point Position { get; }

    /// <summary>The button involved (none for pure motion events).</summary>
    public MouseButton Button { get; }

    /// <summary>Modifier keys held while the event occurred.</summary>
    public KeyModifiers Modifiers { get; }

    /// <summary>Set to true by a handler that consumed the event and stops it from bubbling further.</summary>
    public bool Handled { get; set; }
}

/// <summary>A mouse wheel (or trackpad scroll) event.</summary>
public sealed class WheelEventArgs
{
    /// <summary>Creates a wheel event.</summary>
    public WheelEventArgs(Point position, double deltaX, double deltaY)
    {
        Position = position;
        DeltaX = deltaX;
        DeltaY = deltaY;
    }

    /// <summary>Position in window coordinates.</summary>
    public Point Position { get; }

    /// <summary>Horizontal scroll delta; positive scrolls right.</summary>
    public double DeltaX { get; }

    /// <summary>Vertical scroll delta; positive scrolls down (away from the user).</summary>
    public double DeltaY { get; }

    /// <summary>Set to true by a handler that consumed the event.</summary>
    public bool Handled { get; set; }
}

/// <summary>Text the platform's input method produced (imm/composition aware).</summary>
public sealed class TextInputEventArgs
{
    /// <summary>Creates a text input event.</summary>
    public TextInputEventArgs(string text) => Text = text;

    /// <summary>The entered text, usually a single character.</summary>
    public string Text { get; }

    /// <summary>Set to true by a handler that consumed the event.</summary>
    public bool Handled { get; set; }
}
