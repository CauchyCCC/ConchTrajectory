using UnityEngine.InputSystem;
using Device = InControl.InputDevice;
using Control = InControl.InputControlType;

namespace ConchTrajectory;

// Adjacent tap/hold pairs share one physical button. Names are also the config values.
internal enum PadBinding
{
    None, L3, HoldL3, R3, HoldR3, LB, HoldLB, RB, HoldRB, LT, HoldLT, RT, HoldRT,
    South, HoldSouth, East, HoldEast, West, HoldWest, North, HoldNorth,
    DPadUp, HoldDPadUp, DPadRight, HoldDPadRight, DPadDown, HoldDPadDown, DPadLeft, HoldDPadLeft
}

internal static class Pad
{
    internal const float HoldSeconds = .65f;
    internal const int Count = (int)PadBinding.HoldDPadLeft + 1;
    private static readonly Control[] controls =
    {
        Control.LeftStickButton, Control.RightStickButton, Control.LeftBumper, Control.RightBumper,
        Control.LeftTrigger, Control.RightTrigger, Control.Action1, Control.Action2, Control.Action3,
        Control.Action4, Control.DPadUp, Control.DPadRight, Control.DPadDown, Control.DPadLeft
    };

    internal static int Index(PadBinding b) => b > PadBinding.None && (int)b < Count ? ((int)b - 1) / 2 : -1;
    internal static bool Long(PadBinding b) => ((int)b & 1) == 0 && b != PadBinding.None;
    internal static PadBinding Binding(int index, bool hold) => (PadBinding)(2 * index + (hold ? 2 : 1));

    // Prefer the same device as the game's menu, including Steam Input. InControl may
    // activate its wrapper one frame after Unity reports a button. Keep one identity
    // throughout the press so the handoff cannot look like an unplug or a second tap.
    internal static object? Current
    {
        get
        {
            var device = InControl.InputManager.ActiveDevice;
            if (device is InControl.NewUnityInputDevice unity)
                return unity.IsAttached && unity.UnityGamepad?.added == true ? unity.UnityGamepad : Gamepad.current;
            if (device != null && device.IsAttached && device.DeviceClass == InControl.InputDeviceClass.Controller)
                return device;
            return Gamepad.current;
        }
    }

    internal static bool Down(object? device, int index)
    {
        if (index < 0 || index >= controls.Length) return false;
        if (device is Device native) return native.GetControl(controls[index])?.IsPressed == true;
        if (!(device is Gamepad pad) || !pad.added) return false;
        return index switch
        {
            0 => pad.leftStickButton.isPressed, 1 => pad.rightStickButton.isPressed,
            2 => pad.leftShoulder.isPressed, 3 => pad.rightShoulder.isPressed,
            4 => pad.leftTrigger.isPressed, 5 => pad.rightTrigger.isPressed,
            6 => pad.buttonSouth.isPressed, 7 => pad.buttonEast.isPressed,
            8 => pad.buttonWest.isPressed, 9 => pad.buttonNorth.isPressed,
            10 => pad.dpad.up.isPressed, 11 => pad.dpad.right.isPressed,
            12 => pad.dpad.down.isPressed, 13 => pad.dpad.left.isPressed,
            _ => false
        };
    }

    internal static int FirstDown(object? device)
    {
        for (int i = 0; i < controls.Length; i++)
            if (Down(device, i)) return i;
        return -1;
    }
}

internal enum Command { None, Toggle, Reload }

internal sealed class PadShortcuts
{
    private object? current;
    private PadBinding toggle, reload;
    private Button a, b;

    // Arm on neutral, so reconnecting, tabbing back or leaving the menu with a button
    // held cannot be interpreted as a fresh shortcut. Resolve paired taps on release.
    private struct Button
    {
        private float start;
        private bool armed, wasDown, fired;

        internal bool Poll(bool down, float now, bool longPress, bool paired)
        {
            if (!armed) { armed = !down; return false; }
            if (down && !wasDown) { start = now; fired = false; }
            bool release = !down && wasDown;
            wasDown = down;
            if (fired || (!down && !release)) return false;
            bool held = now - start >= Pad.HoldSeconds;
            fired = longPress ? held : !paired || (release && !held);
            return fired;
        }
    }

    internal void Reset() { current = null; a = b = default; }

    internal Command Poll(object? device, float now, PadBinding first, PadBinding second)
    {
        if (device == null) { Reset(); return Command.None; }
        if (!ReferenceEquals(device, current) || first != toggle || second != reload)
        {
            Reset();
            current = device; toggle = first; reload = second;
        }
        int i = Pad.Index(first), j = Pad.Index(second);
        bool paired = i == j && first != second;
        bool fireA = a.Poll(Pad.Down(device, i), now, Pad.Long(first), paired);
        bool fireB = b.Poll(Pad.Down(device, j), now, Pad.Long(second), paired);
        return fireA ? Command.Toggle : fireB ? Command.Reload : Command.None;
    }
}
