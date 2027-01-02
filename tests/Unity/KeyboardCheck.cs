using System;
using System.IO;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace ConchTrajectory.Lab;

public sealed partial class Lab
{
    private void KeyboardCheck(Plugin plugin)
    {
        // Synthetic events stay inside this isolated Unity player, without sending OS key strokes.
        var current = Keyboard.current;
        var keyboard = InputSystem.AddDevice<Keyboard>("CT-Lab-Keyboard");
        var file = plugin.Config.ConfigFilePath;
        string original = File.ReadAllText(file);
        try
        {
            void Press(Key key)
            {
                keyboard.MakeCurrent();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                InputSystem.Update();
                plugin.CheckShortcuts();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Array.Empty<Key>()));
                InputSystem.Update();
            }
            Press(Key.F7);
            Check(plugin.Settings.AimEnabled.Value && plugin.Settings.Enabled.Value &&
                File.ReadAllText(file).Contains("AimEnabled = true"), "F7 aim only, saved");
            Press(Key.F7);
            Check(!plugin.Settings.AimEnabled.Value && plugin.Settings.Enabled.Value, "F7 off");
            Press(Key.F8);
            Check(!plugin.Settings.Enabled.Value && File.ReadAllText(file).Contains("Enabled = false"), "F8 off");
            Press(Key.F8);
            Check(plugin.Settings.Enabled.Value, "F8 on");
            var custom = File.ReadAllText(file).Replace("Width = 0.065", "Width = 0.121")
                .Replace("Color = #85FFE1", "Color = #FF7755").Replace("Opacity = 0.68", "Opacity = 0.43");
            File.WriteAllText(file, custom);
            Press(Key.F9);
            Check(Math.Abs(plugin.Settings.Original.Width.Value - .121f) < .0001f && plugin.Settings.Original.Tint.r > .99f &&
                Math.Abs(plugin.Settings.Original.Tint.a - .43f) < .0001f, "F9 config reload");
            Write($"HOTKEY F7=aim only F8=off/on persisted=True F9=live reload width={plugin.Settings.Original.Width.Value} tint={plugin.Settings.Original.Tint}");
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            current?.MakeCurrent();
            File.WriteAllText(file, original);
            plugin.Config.Reload();
        }
    }
}
