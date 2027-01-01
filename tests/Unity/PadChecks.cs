using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Native = InControl.InputControlType;

namespace ConchTrajectory.Lab;

public sealed partial class Lab
{
    private void CheckUpgrade()
    {
        // Upgrade an independent example of the previous release's format in the lab.
        var path = Path.Combine(Paths.ConfigPath, "ct-upgrade-test.cfg");
        File.WriteAllText(path, "[General]\nEnabled = false\nToggleKey = F6\nReloadKey = F7\n" +
            "[Appearance]\nColor = #15DF33\nWidth = 0.091\nOpacity = 0.55\n[Prediction]\nMaxTurns = 4\n");
        var options = new Options(new ConfigFile(path, false));
        Check(!options.Enabled.Value && options.ToggleKey.Value == Key.F6 && options.ReloadKey.Value == Key.F7 &&
            options.TogglePad.Value == PadBinding.L3 && options.ReloadPad.Value == PadBinding.HoldL3,
            "v1.0.0 bindings and gamepad defaults");
        var saved = new Options(new ConfigFile(path, false));
        Check(saved.MaxTurns.Value == 4 && saved.Color.Value == "#15DF33" &&
            Math.Abs(saved.Width.Value - .091f) < .0001f && Math.Abs(saved.Opacity.Value - .55f) < .0001f,
            "v1.0.0 appearance and prediction settings");
        Write("UPGRADE preserved legacy keyboard, appearance and prediction settings, added pad defaults");
    }

    private void PadCheck(Plugin plugin)
    {
        var s = plugin.Settings;
        var file = plugin.Config.ConfigFilePath;
        string saved = File.ReadAllText(file);
        var previous = Gamepad.current;
        var pad = InputSystem.AddDevice<Gamepad>("CT-Lab-Gamepad");
        try
        {
            void Set(GamepadButton? key)
            {
                var state = new GamepadState();
                if (key.HasValue) state = state.WithButton(key.Value);
                InputSystem.QueueStateEvent(pad,state);
                InputSystem.Update();
            }
            void Tick(float t, GamepadButton? key)
            {
                Set(key);
                plugin.CheckShortcuts(pad,t);
            }
            const GamepadButton l = GamepadButton.LeftStick, r = GamepadButton.RightStick;
            Check(s.TogglePad.Value == PadBinding.L3 && s.ReloadPad.Value == PadBinding.HoldL3, "pad defaults");
            Tick(0,null); Tick(.1f,l);
            Check(s.Enabled.Value, "wait for tap");
            Tick(.21f,null);
            Check(!s.Enabled.Value && File.ReadAllText(file).Contains("Enabled = false"), "tap L3 persisted");
            Tick(.4f,l); Tick(.55f,null);
            Check(s.Enabled.Value,"tap L3 on");
            var change = File.ReadAllText(file).Replace("Width = 0.065","Width = 0.099");
            File.WriteAllText(file,change);
            Tick(1,l); Tick(1.5f,l);
            Check(s.Enabled.Value && Math.Abs(s.Width.Value - .065f) < .0001f,"long press pending");
            Tick(1.7f,l);
            Check(s.Enabled.Value && Math.Abs(s.Width.Value - .099f) < .0001f,"hold L3 reload");
            File.WriteAllText(file,saved);
            Tick(2.5f,l); Tick(3,null);
            Check(s.Enabled.Value && Math.Abs(s.Width.Value - .099f) < .0001f,"no repeat or extra tap");
            s.TogglePad.Value = PadBinding.R3;
            Tick(4,null); Tick(5,r); Tick(6,r);
            Check(!s.Enabled.Value,"changed button only once");
            Tick(7,null); Tick(8,r);
            Check(s.Enabled.Value,"R3 on");
            plugin.CheckShortcuts(null,9);
            Tick(10,r); Tick(11,null);
            Check(s.Enabled.Value,"no ghost press after disconnect");
            s.TogglePad.Value = PadBinding.None;
            Tick(12,null); Tick(12.5f,r); Tick(13,null);
            Check(s.Enabled.Value,"disabled pad binding");
            Write("SHORTCUT Unity gamepad: tap, hold, reload, persistence, remap, disable, reconnect OK");

            // Also exercise the controller API actually consumed by HollowKnightInputModule.
            var native = new InControl.InputDevice("CT-Lab-InControl");
            var left = native.AddControl(Native.LeftStickButton,"L3");
            var gestures = new PadShortcuts();
            Command NativePoll(bool down, ulong step)
            {
                left.CommitWithState(down,step,.01f);
                return gestures.Poll(native,step*.01f,PadBinding.L3,PadBinding.HoldL3);
            }
            Check(NativePoll(false,1)==Command.None && NativePoll(true,10)==Command.None &&
                NativePoll(false,12)==Command.Toggle,"InControl tap");
            Check(NativePoll(true,13)==Command.None && NativePoll(true,80)==Command.Reload &&
                NativePoll(true,100)==Command.None && NativePoll(false,110)==Command.None,"InControl hold");
            Check(NativePoll(true,111)==Command.None && NativePoll(false,190)==Command.Reload, "hold across frame gap");
            Write("SHORTCUT InControl: tap, hold, release and missed frame OK");
        }
        finally
        {
            InputSystem.RemoveDevice(pad);
            previous?.MakeCurrent();
            File.WriteAllText(file,saved);
            plugin.Config.Reload();
        }
    }
}
