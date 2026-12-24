using System.Runtime.InteropServices;

namespace SageUI.Software.Hardware;

/// <summary>Common keyboard scan codes (SDL scancode numbering, unchanged in SDL3).</summary>
public enum ScanCode
{
    None = 0,
    A = 4, B = 5, C = 6, D = 7, E = 8, F = 9, G = 10, H = 11, I = 12, J = 13,
    K = 14, L = 15, M = 16, N = 17, O = 18, P = 19, Q = 20, R = 21, S = 22,
    T = 23, U = 24, V = 25, W = 26, X = 27, Y = 28, Z = 29,
    Digit1 = 30, Digit2 = 31, Digit3 = 32, Digit4 = 33, Digit5 = 34,
    Digit6 = 35, Digit7 = 36, Digit8 = 37, Digit9 = 38, Digit0 = 39,
    Enter = 40, Escape = 41, Backspace = 42, Tab = 43, Space = 44,
    Minus = 45, Equals = 46, LeftBracket = 47, RightBracket = 48, Backslash = 49,
    Semicolon = 51, Apostrophe = 52, Grave = 53, Comma = 54, Period = 55, Slash = 56,
    CapsLock = 57, F1 = 58, F2 = 59, F3 = 60, F4 = 61, F5 = 62, F6 = 63,
    F7 = 64, F8 = 65, F9 = 66, F10 = 67, F11 = 68, F12 = 69,
    PrintScreen = 70, ScrollLock = 71, Pause = 72, Insert = 73, Home = 74,
    PageUp = 75, Delete = 76, End = 77, PageDown = 78,
    Right = 79, Left = 80, Down = 81, Up = 82,
    LeftControl = 224, LeftShift = 225, LeftAlt = 226, LeftGui = 227,
    RightControl = 228, RightShift = 229, RightAlt = 230, RightGui = 231,
}

/// <summary>Mouse buttons as reported by the raw device state.</summary>
public enum HardwareMouseButton
{
    Left = 1, Middle = 2, Right = 3, X1 = 4, X2 = 5,
}

/// <summary>Standard gamepad buttons (SDL3 SDL_GamepadButton numbering).</summary>
public enum ControllerButton
{
    South = 0, East = 1, West = 2, North = 3,   // South is the Xbox "A" position
    Back = 4, Guide = 5, Start = 6,
    LeftStick = 7, RightStick = 8, LeftShoulder = 9, RightShoulder = 10,
    DpadUp = 11, DpadDown = 12, DpadLeft = 13, DpadRight = 14,
    Touchpad = 15,
}

/// <summary>Standard gamepad axes (SDL3 SDL_GamepadAxis numbering); range -32768..32767.</summary>
public enum ControllerAxis
{
    LeftX = 0, LeftY = 1, RightX = 2, RightY = 3, TriggerLeft = 4, TriggerRight = 5,
}

/// <summary>A snapshot of raw keyboard state taken at the last <see cref="InputService.Poll"/>.</summary>
public sealed class KeyboardState
{
    byte[] _keys = [];

    internal void Update(IntPtr statePtr, int count)
    {
        if (statePtr == IntPtr.Zero || count <= 0) { _keys = []; return; }
        _keys = new byte[count];
        Marshal.Copy(statePtr, _keys, 0, count);
    }

    /// <summary>True while the physical key is held down (raw device state, independent of widget focus).</summary>
    public bool IsDown(ScanCode code) => _keys.Length > (int)code && _keys[(int)code] != 0;

    /// <summary>Number of keys currently held.</summary>
    public int PressedCount
    {
        get
        {
            var n = 0;
            foreach (var k in _keys) if (k != 0) n++;
            return n;
        }
    }

    /// <summary>True when any key is held.</summary>
    public bool AnyKeyDown
    {
        get
        {
            foreach (var k in _keys) if (k != 0) return true;
            return false;
        }
    }
}

/// <summary>A snapshot of raw mouse state taken at the last <see cref="InputService.Poll"/>.</summary>
public sealed class MouseState
{
    /// <summary>Pointer position in desktop coordinates.</summary>
    public (int X, int Y) Position { get; internal set; }

    /// <summary>True while the given button is held.</summary>
    public bool IsDown(HardwareMouseButton button) => (Buttons & (1u << ((int)button - 1))) != 0;

    /// <summary>Raw button bitmask (SDL: bit0 left, bit1 middle, bit2 right…).</summary>
    public uint Buttons { get; internal set; }
}

/// <summary>An opened game controller polled directly (no UI event model involved).</summary>
public sealed class HardwareController : IDisposable
{
    readonly IntPtr _handle;
    bool _closed;

    internal HardwareController(uint instanceId, IntPtr handle, string name)
    {
        InstanceId = instanceId;
        _handle = handle;
        Name = name;
    }

    /// <summary>SDL instance id (SDL_JoystickID) of the underlying device.</summary>
    public uint InstanceId { get; }
    /// <summary>Human-readable controller name (model string).</summary>
    public string Name { get; }

    /// <summary>True while the button is held.</summary>
    public bool IsDown(ControllerButton button) =>
        !_closed && SdlHardwareNative.SDL_GetGamepadButton(_handle, (int)button);

    /// <summary>Axis position in [-32768, 32767] (triggers 0..32767).</summary>
    public short Axis(ControllerAxis axis) => _closed ? (short)0 : SdlHardwareNative.SDL_GetGamepadAxis(_handle, (int)axis);

    /// <summary>Axis position normalized to [-1, 1] (triggers 0..1).</summary>
    public double AxisNormalized(ControllerAxis axis) => Axis(axis) / (double)short.MaxValue;

    /// <summary>
    /// Rumbles the controller (low/high frequency motors 0..1, duration in ms). Returns false
    /// when unsupported by the driver.
    /// </summary>
    public bool Rumble(double lowFrequency, double highFrequency, int durationMs)
    {
        if (_closed) return false;
        try
        {
            return SdlHardwareNative.SDL_RumbleGamepad(_handle,
                (ushort)(Math.Clamp(lowFrequency, 0, 1) * 0xFFFF),
                (ushort)(Math.Clamp(highFrequency, 0, 1) * 0xFFFF),
                (uint)Math.Max(0, durationMs));
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    /// <summary>Closes the controller.</summary>
    public void Dispose()
    {
        if (_closed) return;
        _closed = true;
        SdlHardwareNative.SDL_CloseGamepad(_handle);
    }
}

/// <summary>
/// Direct input-device access: raw keyboard and mouse state polled straight from the devices
/// (independent of widget focus and the SageUI event model) plus game-controller support with
/// rumble. Call <see cref="Poll"/> to refresh the snapshot; it pumps SDL events **without
/// consuming them**, so it is safe to use alongside a running SageUI app loop.
/// </summary>
public sealed class InputService
{
    readonly List<HardwareController> _controllers = [];

    /// <summary>Keyboard snapshot (refreshed by <see cref="Poll"/>).</summary>
    public KeyboardState Keyboard { get; } = new();

    /// <summary>Mouse snapshot (refreshed by <see cref="Poll"/>).</summary>
    public MouseState Mouse { get; } = new();

    /// <summary>Opened game controllers (refreshed by <see cref="Poll"/>; hot-plug detection happens when events are processed).</summary>
    public IReadOnlyList<HardwareController> Controllers => _controllers;

    /// <summary>
    /// Polls all input devices: pumps events (non-destructive), snapshots keyboard/mouse state
    /// and refreshes the controller list. Safe to call from a timer alongside a running app.
    /// </summary>
    public void Poll()
    {
        Hardware.RequireSubsystem(HardwareSubsystems.Input, "input polling");

        // Pump updates the keyboard state array without consuming the event queue.
        SdlHardwareNative.SDL_PumpEvents();
        var state = SdlHardwareNative.SDL_GetKeyboardState(out var count);
        Keyboard.Update(state, count);
        Mouse.Buttons = SdlHardwareNative.SDL_GetMouseState(out var mx, out var my);
        Mouse.Position = ((int)mx, (int)my);

        RefreshControllers();
    }

    void RefreshControllers()
    {
        var ids = SdlHardwareNative.ReadDeviceIds(SdlHardwareNative.SDL_GetJoysticks(out var count), count);
        var opened = _controllers.Select(c => c.InstanceId).ToHashSet();
        foreach (var id in ids)
        {
            if (!SdlHardwareNative.SDL_IsGamepad(id)) continue;
            if (opened.Contains(id)) continue;
            var handle = SdlHardwareNative.SDL_OpenGamepad(id);
            if (handle == IntPtr.Zero) continue;
            var namePtr = SdlHardwareNative.SDL_GetGamepadName(handle);
            _controllers.Add(new HardwareController(id, handle, namePtr != IntPtr.Zero ? Marshal.PtrToStringUTF8(namePtr) : $"Controller {id}"));
        }
        // Drop controllers that disappeared (instance id no longer present).
        for (var i = _controllers.Count - 1; i >= 0; i--)
        {
            if (!ids.Contains(_controllers[i].InstanceId))
            {
                _controllers[i].Dispose();
                _controllers.RemoveAt(i);
            }
        }
    }

    /// <summary>Closes all opened controllers (called automatically on <see cref="Hardware.Shutdown"/>).</summary>
    public void CloseControllers()
    {
        foreach (var c in _controllers) c.Dispose();
        _controllers.Clear();
    }
}
