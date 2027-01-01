using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ConchTrajectory;

internal sealed partial class SettingsMenu
{
    private int capturing = -1, pressedButton = -1;
    private float started, buttonTime;
    private object? device;
    private bool ready, holdShown;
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
        return (Pad.Long(binding) ? L("长按 ", "Hold ") : L("短按 ", "Tap ")) + button;
    }

    private void CyclePad(int index, int direction)
    {
        var target = index == 2 ? Settings.TogglePad : Settings.ReloadPad;
        var other = index == 2 ? Settings.ReloadPad : Settings.TogglePad;
        int value = (int)target.Value;
        do { value = (value + Pad.Count + direction) % Pad.Count; }
        while (value != 0 && value == (int)other.Value);
        target.Value = (PadBinding)value;
    }

    private void StartCapture(int index)
    {
        ignoreFrame = Time.frameCount;
        hintOverride = null;
        capturing = index;
        pressedButton = -1;
        device = null;
        ready = false;
        holdShown = false;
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
        if (capturing < 2)
        {
            if (keyboard == null) return;
            foreach (var k in keyboard.allKeys)
            {
                // Some layouts include null slots in allKeys. An idle recorder must
                // stay open even if the player takes a moment to choose a key.
                if (k?.wasPressedThisFrame != true) continue;
                Key value = k.keyCode == Key.Backspace || k.keyCode == Key.Delete ? Key.None : k.keyCode;
                var target = capturing == 0 ? Settings.ToggleKey : Settings.ReloadKey;
                var other = capturing == 0 ? Settings.ReloadKey : Settings.ToggleKey;
                if (value != Key.None && other.Value == value) { StopCapture(conflict); return; }
                target.Value = value;
                StopCapture(L("已保存", "Saved"));
                return;
            }
            return;
        }

        if (pressedButton == -1)
        {
            pressedButton = Pad.FirstDown(pad);
            device = pad;
            buttonTime = now;
            return;
        }
        if (!ReferenceEquals(pad, device)) { StopCapture(L("手柄已断开", "Gamepad disconnected.")); return; }
        // Finish after release, even on a hold. Otherwise a held D-pad can move
        // the focus or immediately edit the newly recorded binding.
        if (Pad.Down(pad, pressedButton))
        {
            if (!holdShown && now - buttonTime >= Pad.HoldSeconds)
            {
                rows[capturing].Value!.text = PadName(Pad.Binding(pressedButton, true)) + "\n";
                holdShown = true;
            }
            return;
        }
        var binding = Pad.Binding(pressedButton, now - buttonTime >= Pad.HoldSeconds);
        var entry = capturing == 2 ? Settings.TogglePad : Settings.ReloadPad;
        var sibling = capturing == 2 ? Settings.ReloadPad : Settings.TogglePad;
        if (binding == sibling.Value) { StopCapture(conflict); return; }
        entry.Value = binding;
        StopCapture(L("已保存。游戏原有按键仍有效。", "Saved. Original game actions still apply."));
    }
}
