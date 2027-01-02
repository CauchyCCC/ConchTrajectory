using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ConchTrajectory;

internal sealed partial class SettingsMenu
{
    private int capturing = -1, pressedButton = -1;
    private float started;
    private ButtonGesture record;
    private object? device;
    private bool ready, held;
    internal bool Capturing => capturing >= 0;

    private string KeyName(Key key) => key == Key.None ? L("未绑定", "Off") : key.ToString();

    private string PadName(PadBinding binding)
    {
        int index = Pad.Index(binding);
        if (index < 0) return L("未绑定", "Off");
        string button = index switch
        {
            0 => "L3", 1 => "R3", 2 => "LB", 3 => "RB", 4 => "LT", 5 => "RT",
            6 => L("下方键", "South"), 7 => L("右侧键", "East"),
            8 => L("左侧键", "West"), 9 => L("上方键", "North"),
            10 => L("十字键上", "D-pad Up"), 11 => L("十字键右", "D-pad Right"),
            12 => L("十字键下", "D-pad Down"), _ => L("十字键左", "D-pad Left")
        };
        string gesture = Pad.Kind(binding) switch
        {
            Gesture.Hold => L("长按 ", "Hold "),
            Gesture.Double => L("双击 ", "Double tap "),
            _ => L("单击 ", "Tap ")
        };
        return gesture + button;
    }

    private ConfigEntry<Key> KeyEntry(int index) => index == 0 ? Settings.AimKey :
        index == 1 ? Settings.ToggleKey : Settings.ReloadKey;
    private ConfigEntry<PadBinding> PadEntry(int index) => index == 3 ? Settings.AimPad :
        index == 4 ? Settings.TogglePad : Settings.ReloadPad;

    private bool Conflicts(int index, PadBinding binding)
    {
        if (binding == PadBinding.None) return false;
        for (int i = 3; i < 6; i++)
            if (i != index && PadEntry(i).Value == binding) return true;
        return false;
    }

    private void CyclePad(int index, int direction)
    {
        var target = PadEntry(index);
        int value = Pad.Order(target.Value);
        do { value = (value + Pad.Count + direction) % Pad.Count; }
        while (Conflicts(index, Pad.At(value)));
        target.Value = Pad.At(value);
    }

    private void StartCapture(int index)
    {
        ignoreFrame = Time.frameCount;
        hintOverride = null;
        capturing = index;
        pressedButton = -1;
        device = null;
        ready = false;
        held = false;
        record = default;
        started = Time.unscaledTime;
        Render();
    }

    private void StopCapture(string? message)
    {
        ignoreFrame = Time.frameCount;
        capturing = -1;
        device = null;
        Render();
        if (message != null) Notice(message);
    }

    private void Listen()
    {
        if (Time.frameCount == ignoreFrame) return;
        float now = Time.unscaledTime;
        var keyboard = Keyboard.current;
        if (now - started >= 10 || keyboard?.escapeKey.wasPressedThisFrame == true)
        {
            StopCapture(L("已取消，保留原按键", "Cancelled. Shortcut unchanged."));
            return;
        }
        var pad = Pad.Current;
        if (!ready)
        {
            // Do not bind the key/button used to open the recorder.
            ready = keyboard?.anyKey.isPressed != true && Pad.FirstDown(pad) < 0;
            return;
        }
        string conflict = L("与另一项快捷键重复，保留原设置", "Already assigned. Shortcut unchanged.");
        if (capturing < 3)
        {
            if (keyboard == null) return;
            foreach (var k in keyboard.allKeys)
            {
                // Some layouts include null slots in allKeys. An idle recorder must
                // stay open even if the player takes a moment to choose a key.
                if (k?.wasPressedThisFrame != true) continue;
                Key value = k.keyCode == Key.Backspace || k.keyCode == Key.Delete ? Key.None : k.keyCode;
                if (value != Key.None)
                    for (int i = 0; i < 3; ++i)
                        if (i != capturing && KeyEntry(i).Value == value) { StopCapture(conflict); return; }
                KeyEntry(capturing).Value = value;
                StopCapture(L("已保存", "Saved"));
                return;
            }
            return;
        }

        if (pressedButton == -1)
        {
            pressedButton = Pad.FirstDown(pad);
            if (pressedButton == -1) return;
            device = pad;
            record.Poll(false, now, true, true);
        }
        if (!ReferenceEquals(pad, device)) { StopCapture(L("手柄已断开", "Gamepad disconnected.")); return; }
        // Use the gameplay recogniser while recording too. Always wait for release
        // so a held D-pad cannot change the row after the recording completes.
        bool down = Pad.Down(pad, pressedButton);
        var gesture = record.Poll(down, now, true, true);
        if (gesture == Gesture.Hold)
        {
            rows[capturing].Value!.text = PadName(Pad.Binding(pressedButton, Gesture.Hold)) + "\n";
            held = true;
        }
        if (held)
        {
            if (down) return;
            gesture = Gesture.Hold;
        }
        if (!gesture.HasValue) return;
        var binding = Pad.Binding(pressedButton, gesture.Value);
        if (Conflicts(capturing, binding)) { StopCapture(conflict); return; }
        PadEntry(capturing).Value = binding;
        StopCapture(L("已保存。游戏原有按键仍有效。", "Saved. Original game actions still apply."));
    }
}
