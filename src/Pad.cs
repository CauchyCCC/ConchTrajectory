using UnityEngine.InputSystem;
using Device = InControl.InputDevice;
using Control = InControl.InputControlType;

namespace ConchTrajectory;

// Keep the original 1.1 enum values for manually edited numeric bindings.
internal enum PadBinding
{
    None, L3, HoldL3, R3, HoldR3, LB, HoldLB, RB, HoldRB, LT, HoldLT, RT, HoldRT,
    South, HoldSouth, East, HoldEast, West, HoldWest, North, HoldNorth,
    DPadUp, HoldDPadUp, DPadRight, HoldDPadRight, DPadDown, HoldDPadDown, DPadLeft, HoldDPadLeft,
    DoubleL3, DoubleR3, DoubleLB, DoubleRB, DoubleLT, DoubleRT, DoubleSouth, DoubleEast,
    DoubleWest, DoubleNorth, DoubleDPadUp, DoubleDPadRight, DoubleDPadDown, DoubleDPadLeft
}

internal enum Gesture { Tap, Double, Hold }

internal static class Pad
{
    internal const float HoldSeconds = .65f, DoubleSeconds = .28f;
    internal const int ButtonCount = 14;
    internal const int Count = 1 + ButtonCount * 3;
    private static readonly Control[] controls =
    {
        Control.LeftStickButton, Control.RightStickButton, Control.LeftBumper, Control.RightBumper,
        Control.LeftTrigger, Control.RightTrigger, Control.Action1, Control.Action2, Control.Action3,
        Control.Action4, Control.DPadUp, Control.DPadRight, Control.DPadDown, Control.DPadLeft
    };

    internal static int Index(PadBinding b) => (int)b <= 0 || (int)b >= Count ? -1 :
        b >= PadBinding.DoubleL3 ? b - PadBinding.DoubleL3 : ((int)b - 1) / 2;
    internal static Gesture Kind(PadBinding b) => b >= PadBinding.DoubleL3 ? Gesture.Double :
        ((int)b & 1) == 0 && b != PadBinding.None ? Gesture.Hold : Gesture.Tap;
    internal static PadBinding Binding(int index, Gesture kind) => kind == Gesture.Double
        ? PadBinding.DoubleL3 + index : (PadBinding)(2 * index + (kind == Gesture.Hold ? 2 : 1));

    // Present tap / double tap / hold together for each button in the menu.
    internal static int Order(PadBinding b) => Index(b) < 0 ? 0 : 1 + 3 * Index(b) + (int)Kind(b);
    internal static PadBinding At(int index) => index == 0 ? PadBinding.None :
        Binding((index - 1) / 3, (Gesture)((index - 1) % 3));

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

internal enum Command { None, Toggle, Reload, Aim }

// One state machine per physical button. A pending tap is consumed by the
// second press or by a hold. Disconnects and modal menus discard pending taps.
internal struct ButtonGesture
{
    private float start, deadline;
    private bool armed, wasDown, fired, pending, second;

    internal Gesture? Poll(bool down, float now, bool allowDouble, bool allowHold)
    {
        if (!armed) { armed = !down; return null; }
        bool due = pending && now >= deadline;
        if (due) pending = false;
        if (down && !wasDown)
        {
            start = now;
            fired = false;
            second = pending;
            pending = false;
        }
        bool release = !down && wasDown;
        wasDown = down;
        if (!fired && (down || release))
        {
            if (allowHold && now - start >= Pad.HoldSeconds)
            {
                fired = true;
                return Gesture.Hold;
            }
            if (release || (!allowDouble && !allowHold))
            {
                fired = true;
                if (second) return Gesture.Double;
                if (!allowDouble) return Gesture.Tap;
                pending = true;
                deadline = now + Pad.DoubleSeconds;
            }
        }
        return due ? Gesture.Tap : (Gesture?)null;
    }
}

internal sealed class PadShortcuts
{
    private object? current;
    private PadBinding toggle, reload, aim;
    private readonly ButtonGesture[] buttons = new ButtonGesture[Pad.ButtonCount];

    internal void Reset()
    {
        if (current == null) return;
        current = null;
        System.Array.Clear(buttons, 0, buttons.Length);
    }

    internal Command Poll(object? device, float now, PadBinding first, PadBinding second, PadBinding third)
    {
        if (device == null) { Reset(); return Command.None; }
        if (!ReferenceEquals(device, current) || first != toggle || second != reload || third != aim)
        {
            Reset();
            current = device; toggle = first; reload = second; aim = third;
        }
        var i = Pad.Index(first);
        var j = Pad.Index(second);
        var k = Pad.Index(third);
        Command a = Read(i, now);
        Command b = j == i ? Command.None : Read(j, now);
        Command c = k == i || k == j ? Command.None : Read(k, now);
        return a != Command.None ? a : b != Command.None ? b : c;
    }

    private bool Uses(PadBinding value) => value == aim || value == toggle || value == reload;

    private Command Read(int index, float now)
    {
        if (index < 0) return Command.None;
        var result = buttons[index].Poll(Pad.Down(current, index), now,
            Uses(Pad.Binding(index, Gesture.Double)), Uses(Pad.Binding(index, Gesture.Hold)));
        if (!result.HasValue) return Command.None;
        var action = Pad.Binding(index, result.Value);
        return action == toggle ? Command.Toggle : action == reload ? Command.Reload :
            action == aim ? Command.Aim : Command.None;
    }
}
