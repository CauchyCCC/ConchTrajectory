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
            options.TogglePad.Value == PadBinding.DoubleL3 && options.AimPad.Value == PadBinding.L3 && options.ReloadPad.Value == PadBinding.HoldL3,
            "v1.0.0 bindings and gamepad defaults");
        var saved = new Options(new ConfigFile(path, false));
        Check(saved.MaxTurns.Value == 4 && saved.Original.Color.Value == "#15DF33" &&
            Math.Abs(saved.Original.Width.Value - .091f) < .0001f && Math.Abs(saved.Original.Opacity.Value - .55f) < .0001f,
            "v1.0.0 appearance and prediction settings");
        Check(saved.Returned.Color.Value == saved.Original.Color.Value &&
            saved.Returned.Width.Value == saved.Original.Width.Value && saved.AimKey.Value == Key.None,
            "legacy appearance copied and existing F7 respected");
        saved.Returned.Color.Value = "#988166";
        var again = new Options(new ConfigFile(path, false));
        Check(again.Returned.Color.Value == "#988166" && again.Original.Color.Value == "#15DF33",
            "one-time migration");
        File.WriteAllText(path, "[General]\nTogglePad = L3\nReloadPad = HoldL3\n");
        var standard = new Options(new ConfigFile(path, false));
        Check(standard.TogglePad.Value == PadBinding.DoubleL3 && standard.AimPad.Value == PadBinding.L3,
            "1.1 default migration");
        File.WriteAllText(path, "[General]\nTogglePad = L3\nReloadPad = HoldRB\n");
        var custom = new Options(new ConfigFile(path, false));
        Check(custom.TogglePad.Value == PadBinding.L3 && custom.ReloadPad.Value == PadBinding.HoldRB &&
            custom.AimPad.Value == PadBinding.None, "custom bindings respected");
        Write("UPGRADE preserved legacy keyboard, gamepad and prediction settings, copied style once");
        File.WriteAllText(path, "[General]\nSplitProfiles = true\nAimPad = RB\nAimEnabled = true\n" +
            "[Appearance]\nColor = #338877\nOpacity = 0.45\n[Deflected]\nColor = #AA3300\nWidth = 0.12\n" +
            "[Conchcutter]\nColor = #9966CC\n");
        var upgraded = new Options(new ConfigFile(path, false));
        Check(upgraded.AimEnabled.Value && upgraded.AimPad.Value == PadBinding.RB &&
            upgraded.Original.Color.Value == "#338877" && upgraded.Original.Opacity.Value == .45f &&
            upgraded.Returned.Color.Value == "#AA3300" && upgraded.Returned.Width.Value == .12f &&
            upgraded.Cutter.Color.Value == "#9966CC" && upgraded.Cutter.FadeStrength == null &&
            upgraded.Original.Fade == .8f && upgraded.Returned.Fade == .8f, "1.2.0 independent styles on upgrade");
        Write("UPGRADE 1.2.0 profiles, bindings and aim preserved. Fade added to enemy styles only.");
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
            Check(s.TogglePad.Value == PadBinding.DoubleL3 && s.AimPad.Value == PadBinding.L3 &&
                s.ReloadPad.Value == PadBinding.HoldL3 && !s.AimEnabled.Value, "pad defaults");
            for (int i = 0; i < Pad.Count; ++i)
                Check(Pad.Order(Pad.At(i)) == i, "binding round trip");
            Tick(0,null); Tick(.10f,l); Tick(.15f,null); Tick(.27f,null);
            Check(s.Enabled.Value && !s.AimEnabled.Value, "await second tap");
            Tick(.46f,null);
            Check(s.Enabled.Value && s.AimEnabled.Value && File.ReadAllText(file).Contains("AimEnabled = true"),
                "single tap switches only aim");
            Tick(.54f,l); Tick(.64f,null); Tick(.75f,l); Tick(.83f,null); Tick(1.15f,null);
            Check(!s.Enabled.Value && s.AimEnabled.Value, "double tap switches only enemy overlays");
            Tick(1.25f,l); Tick(1.3f,null); Tick(1.42f,l); Tick(1.47f,null); Tick(1.8f,null);
            Check(s.Enabled.Value && s.AimEnabled.Value, "double tap on, no ghost single tap");
            Tick(1.94f,l); Tick(2.04f,null); Tick(2.4f,null);
            Check(!s.AimEnabled.Value && s.Enabled.Value, "single tap off");
            var change = File.ReadAllText(file).Replace("Width = 0.065","Width = 0.099");
            File.WriteAllText(file,change);
            Tick(3,l); Tick(3.5f,l);
            Check(s.Enabled.Value && Math.Abs(s.Original.Width.Value - .065f) < .0001f,"long press pending");
            Tick(3.7f,l);
            Check(!s.AimEnabled.Value && s.Enabled.Value && Math.Abs(s.Original.Width.Value - .099f) < .0001f,"hold L3 reload");
            File.WriteAllText(file,saved);
            Tick(4.5f,l); Tick(5,null); Tick(5.5f,null);
            Check(!s.AimEnabled.Value && s.Enabled.Value && Math.Abs(s.Original.Width.Value - .099f) < .0001f,"no repeat or extra tap");
            s.TogglePad.Value = PadBinding.R3;
            Tick(6,null); Tick(7,r); Tick(8,r);
            Check(!s.Enabled.Value,"changed button only once");
            Tick(9,null); Tick(10,r);
            Check(s.Enabled.Value,"R3 on");
            plugin.CheckShortcuts(null,11);
            Tick(12,r); Tick(13,null);
            Check(s.Enabled.Value,"no ghost press after disconnect");
            s.TogglePad.Value = PadBinding.None;
            Tick(14,null); Tick(14.5f,r); Tick(15,null);
            Check(s.Enabled.Value,"disabled pad binding");
            Write("SHORTCUT Unity gamepad: tap aim, double toggle, hold reload, persistence, remap, disable, reconnect OK");

            // Also exercise the controller API actually consumed by HollowKnightInputModule.
            var native = new InControl.InputDevice("CT-Lab-InControl");
            var left = native.AddControl(Native.LeftStickButton,"L3");
            var gestures = new PadShortcuts();
            Command NativePoll(bool down, ulong step)
            {
                left.CommitWithState(down,step,.01f);
                return gestures.Poll(native,step*.01f,PadBinding.DoubleL3,PadBinding.HoldL3,PadBinding.L3);
            }
            Check(NativePoll(false,1)==Command.None && NativePoll(true,10)==Command.None &&
                NativePoll(false,12)==Command.None && NativePoll(false,41)==Command.Aim,"InControl tap");
            Check(NativePoll(true,50)==Command.None && NativePoll(false,56)==Command.None &&
                NativePoll(true,68)==Command.None && NativePoll(false,74)==Command.Toggle &&
                NativePoll(false,104)==Command.None,"InControl double tap");
            Check(NativePoll(true,110)==Command.None && NativePoll(true,180)==Command.Reload &&
                NativePoll(true,210)==Command.None && NativePoll(false,215)==Command.None,"InControl hold");
            Check(NativePoll(true,218)==Command.None && NativePoll(false,300)==Command.Reload, "hold across frame gap");
            NativePoll(true,310); NativePoll(false,316); gestures.Reset();
            Check(NativePoll(false,365)==Command.None, "pending tap lost on pause");
            NativePoll(true,370); NativePoll(false,376); NativePoll(true,383);
            Check(NativePoll(true,460)==Command.Reload && NativePoll(false,465)==Command.None &&
                NativePoll(false,510)==Command.None, "long second press cannot leak tap or double");
            Write("SHORTCUT InControl: single, double, hold, reset, late release and missed frame OK");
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
