using SageUI.X11;

namespace SageUI.Tests;

/// <summary>
/// Tests for SageUI's native X11 backend that run headless: the XEvent buffer decoder and the
/// keysym → Key mapping. Display-dependent behavior is verified separately under Xvfb.
/// </summary>
public class X11Tests
{
    static byte[] NewEvent(int type)
    {
        var e = new byte[X11Native.XEVENT_SIZE];
        BitConverter.GetBytes(type).CopyTo(e, 0);
        return e;
    }

    // ── Keysym mapping ───────────────────────────────────────────────────────

    [Fact]
    public void Keysym_PrintableAscii_MapsDirectly()
    {
        Assert.Equal(Key.Space, X11Keysym.Map(0x20));
        Assert.Equal(Key.D5, X11Keysym.Map('5'));
        Assert.Equal(Key.Semicolon, X11Keysym.Map(0x3B));
        Assert.Equal(Key.Question, X11Keysym.Map(0x3F));
        Assert.Equal((Key)0x7E, X11Keysym.Map(0x7E));
    }

    [Fact]
    public void Keysym_Letters_NormalizeToUpper()
    {
        Assert.Equal(Key.A, X11Keysym.Map(0x61)); // XK_a → A
        Assert.Equal(Key.Z, X11Keysym.Map(0x7A)); // XK_z → Z
        Assert.Equal(Key.A, X11Keysym.Map(0x41)); // already-uppercase keysym
    }

    [Fact]
    public void Keysym_Specials_MapToSdlKeycodes()
    {
        Assert.Equal(Key.Backspace, X11Keysym.Map(0xFF08));
        Assert.Equal(Key.Tab, X11Keysym.Map(0xFF09));
        Assert.Equal(Key.Enter, X11Keysym.Map(0xFF0D));
        Assert.Equal(Key.Enter, X11Keysym.Map(0xFF8D)); // KP_Enter
        Assert.Equal(Key.Escape, X11Keysym.Map(0xFF1B));
        Assert.Equal(Key.Delete, X11Keysym.Map(0xFFFF));
        Assert.Equal(Key.Insert, X11Keysym.Map(0xFF63));
    }

    [Fact]
    public void Keysym_Navigation_MapsCorrectly()
    {
        Assert.Equal(Key.Home, X11Keysym.Map(0xFF50));
        Assert.Equal(Key.Left, X11Keysym.Map(0xFF51));
        Assert.Equal(Key.Up, X11Keysym.Map(0xFF52));
        Assert.Equal(Key.Right, X11Keysym.Map(0xFF53));
        Assert.Equal(Key.Down, X11Keysym.Map(0xFF54));
        Assert.Equal(Key.PageUp, X11Keysym.Map(0xFF55));
        Assert.Equal(Key.PageDown, X11Keysym.Map(0xFF56));
        Assert.Equal(Key.End, X11Keysym.Map(0xFF57));
    }

    [Fact]
    public void Keysym_ModifiersAndFunctionKeys_MapCorrectly()
    {
        Assert.Equal(Key.ShiftLeft, X11Keysym.Map(0xFFE1));
        Assert.Equal(Key.ShiftRight, X11Keysym.Map(0xFFE2));
        Assert.Equal(Key.ControlLeft, X11Keysym.Map(0xFFE3));
        Assert.Equal(Key.ControlRight, X11Keysym.Map(0xFFE4));
        Assert.Equal(Key.AltLeft, X11Keysym.Map(0xFFE9));
        Assert.Equal(Key.MetaLeft, X11Keysym.Map(0xFFEB));
        Assert.Equal(Key.MetaRight, X11Keysym.Map(0xFFEC));
        Assert.Equal(Key.CapsLock, X11Keysym.Map(0xFFE5));
        Assert.Equal(Key.F1, X11Keysym.Map(0xFFBE));
        Assert.Equal(Key.F10, X11Keysym.Map(0xFFC7));
        Assert.Equal(Key.F12, X11Keysym.Map(0xFFC9));
    }

    [Fact]
    public void Keysym_KeypadDigits_MapToDigits()
    {
        Assert.Equal(Key.D0, X11Keysym.Map(0xFFB0));
        Assert.Equal(Key.D9, X11Keysym.Map(0xFFB9));
    }

    [Fact]
    public void Keysym_Unknown_MapsToNone()
    {
        Assert.Equal(Key.None, X11Keysym.Map(0x0));
        Assert.Equal(Key.None, X11Keysym.Map(0x1000FF)); // unassigned range
    }

    // ── Event decoding ───────────────────────────────────────────────────────

    [Fact]
    public void Decoder_KeyPress_FieldsDecode()
    {
        var e = NewEvent(2 /* X_KeyPress */);
        BitConverter.GetBytes((ulong)0x1234).CopyTo(e, X11EventDecoder.OffWindow);
        BitConverter.GetBytes((ulong)987654321L).CopyTo(e, X11EventDecoder.OffTime);
        BitConverter.GetBytes(311).CopyTo(e, X11EventDecoder.OffX);
        BitConverter.GetBytes(222).CopyTo(e, X11EventDecoder.OffY);
        BitConverter.GetBytes((uint)0x15).CopyTo(e, X11EventDecoder.OffState); // Shift|Ctrl|Mod1
        BitConverter.GetBytes((uint)38).CopyTo(e, X11EventDecoder.OffKeycode);

        Assert.Equal(2, X11EventDecoder.Type(e));
        Assert.Equal(0x1234UL, X11EventDecoder.Window(e));
        Assert.Equal(987654321UL, X11EventDecoder.Time(e));
        Assert.Equal(311, X11EventDecoder.X(e));
        Assert.Equal(222, X11EventDecoder.Y(e));
        Assert.Equal(21u, X11EventDecoder.State(e));
        Assert.Equal(38, X11EventDecoder.Keycode(e));
    }

    [Fact]
    public void Decoder_Modifiers_MapCorrectly()
    {
        Assert.Equal(KeyModifiers.None, X11EventDecoder.MapModifiers(0));
        Assert.Equal(KeyModifiers.Shift, X11EventDecoder.MapModifiers(1));
        Assert.Equal(KeyModifiers.Control, X11EventDecoder.MapModifiers(4));
        Assert.Equal(KeyModifiers.Alt, X11EventDecoder.MapModifiers(8));
        Assert.Equal(KeyModifiers.Meta, X11EventDecoder.MapModifiers(64));
        Assert.Equal(KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt,
            X11EventDecoder.MapModifiers(1 | 4 | 8));
    }

    [Fact]
    public void Decoder_ButtonsAndWheel_MapCorrectly()
    {
        Assert.Equal(MouseButton.Left, X11EventDecoder.MapButton(1));
        Assert.Equal(MouseButton.Middle, X11EventDecoder.MapButton(2));
        Assert.Equal(MouseButton.Right, X11EventDecoder.MapButton(3));
        Assert.Equal(MouseButton.X1, X11EventDecoder.MapButton(4));
        Assert.Equal(MouseButton.X2, X11EventDecoder.MapButton(5));

        Assert.Equal(1, X11EventDecoder.WheelDelta(4)); // scroll up (away) → +1, like SDL
        Assert.Equal(-1, X11EventDecoder.WheelDelta(5));
        Assert.Null(X11EventDecoder.WheelDelta(1));
    }

    [Fact]
    public void Decoder_ConfigureNotify_ReadsSize()
    {
        var e = NewEvent(22 /* X_ConfigureNotify */);
        BitConverter.GetBytes(800).CopyTo(e, X11EventDecoder.OffConfigureWidth);
        BitConverter.GetBytes(600).CopyTo(e, X11EventDecoder.OffConfigureHeight);
        Assert.Equal(800, BitConverter.ToInt32(e, X11EventDecoder.OffConfigureWidth));
        Assert.Equal(600, BitConverter.ToInt32(e, X11EventDecoder.OffConfigureHeight));
    }

    [Fact]
    public void Decoder_ClientMessage_ReadsAtoms()
    {
        var e = NewEvent(33 /* X_ClientMessage */);
        BitConverter.GetBytes((ulong)0xABCD).CopyTo(e, X11EventDecoder.OffClientMessageType);
        BitConverter.GetBytes((long)0xDEADBEEF).CopyTo(e, X11EventDecoder.OffClientMessageData0);
        Assert.Equal(0xABCDUL, X11EventDecoder.ClientMessageType(e));
        Assert.Equal(0xDEADBEEFL, X11EventDecoder.ClientMessageData0(e));
    }

    [Fact]
    public void Decoder_SelectionRequest_ReadsFields()
    {
        var e = NewEvent(30 /* X_SelectionRequest */);
        BitConverter.GetBytes((ulong)0x1111).CopyTo(e, X11EventDecoder.OffSelectionRequestor);
        BitConverter.GetBytes((ulong)0x2222).CopyTo(e, X11EventDecoder.OffSelectionSelection);
        BitConverter.GetBytes((ulong)0x3333).CopyTo(e, X11EventDecoder.OffSelectionTarget);
        BitConverter.GetBytes((ulong)0x4444).CopyTo(e, X11EventDecoder.OffSelectionProperty);
        BitConverter.GetBytes((ulong)12345).CopyTo(e, X11EventDecoder.OffSelectionTime);

        Assert.Equal(0x1111UL, X11EventDecoder.SelectionRequestor(e));
        Assert.Equal(0x2222UL, X11EventDecoder.SelectionSelection(e));
        Assert.Equal(0x3333UL, X11EventDecoder.SelectionTarget(e));
        Assert.Equal(0x4444UL, X11EventDecoder.SelectionProperty(e));
        Assert.Equal(12345UL, X11EventDecoder.SelectionTime(e));
    }
}
