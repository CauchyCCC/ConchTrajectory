using System;
using System.Globalization;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ConchTrajectory;

internal sealed partial class SettingsMenu
{
    private enum Page { Appearance, Color, Controls }
    private Page page;
    private string? hintOverride;
    private int resetRow = -1;
    private static readonly string[] palette =
    {
        "#85FFE1", "#9BDCFF", "#BBADFF", "#FF9FD5", "#FF8376", "#FFB75C", "#FFF284", "#B0FF88", "#FFFFFF"
    };
    private int Count => page == Page.Appearance ? 10 : page == Page.Color ? 4 : 6;

    private void PageTo(Page target, int focus)
    {
        page = target;
        ignoreFrame = Time.frameCount;
        selected = focus;
        resetRow = -1;
        hintOverride = null;
        rendering = true;
        try
        {
            int count = Count;
            sample.gameObject.SetActive(page != Page.Controls);
            float step = count == 10 ? 82 : 122;
            float start = count == 10 ? 238 : page == Page.Controls ? 340 : 192;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                row.gameObject.SetActive(i < count);
                if (i >= count) continue;
                ((RectTransform)row.transform).anchoredPosition = new Vector2(0, i == count - 1 ? -570 : (i == count - 2 && page != Page.Color) ? -448 : start - i * step);
                row.Link(rows[(i + count - 1) % count], rows[(i + 1) % count]);
            }
            Render();
            Focus(focus);
            for (int i = 0; i < count; i++) rows[i].DrawFocus(i == focus);
        }
        finally { rendering = false; }
    }

    private void Line(int i, string label, string? value = null, bool arrows = true)
    {
        var row = rows[i];
        row.Label.text = label + "\n";
        row.Label.alignment = value == null ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
        row.Label.rectTransform.anchoredPosition = new Vector2(value == null ? 0 : -262, 0);
        row.Label.rectTransform.sizeDelta = new Vector2(value == null ? 1140 : 696, 78);
        row.Value!.text = value == null ? "" : value + "\n";
        row.Adjustable = arrows && value != null;
        row.PositionCursors(value == null);
    }

    private void Render()
    {
        var s = Settings;
        sample.SetVerticesDirty();
        switch (page)
        {
            case Page.Appearance:
                title.text = L("弹道预测", "ConchTrajectory") + "\n";
                Line(0, L("显示轨迹", "Show paths"), s.Enabled.Value ? L("开启", "On") : L("关闭", "Off"));
                Line(1, L("轨迹颜色", "Colour"), "#" + ColorUtility.ToHtmlStringRGB(s.Tint));
                Line(2, L("不透明度", "Opacity"), Mathf.RoundToInt(s.Opacity.Value * 100) + "%");
                Line(3, L("线宽", "Line width"), Number(s.Width));
                Line(4, L("反弹点半径", "Bounce radius"), Number(s.DotRadius));
                Line(5, L("虚线长度", "Dash length"), Number(s.Dash));
                Line(6, L("虚线间距", "Gap length"), Number(s.Gap));
                Line(7, L("快捷键设置", "Shortcuts"));
                Line(8, L("恢复默认外观", "Reset appearance"));
                break;
            case Page.Color:
                title.text = L("自定义颜色", "Custom colour") + "\n";
                Color32 c = s.Tint;
                Line(0, L("红", "Red"), c.r.ToString());
                Line(1, L("绿", "Green"), c.g.ToString());
                Line(2, L("蓝", "Blue"), c.b.ToString());
                break;
            case Page.Controls:
                title.text = L("快捷键设置", "Shortcuts") + "\n";
                Line(0, L("键盘   开关轨迹", "Keyboard   Toggle"), KeyName(s.ToggleKey.Value), false);
                Line(1, L("键盘   重载配置", "Keyboard   Reload"), KeyName(s.ReloadKey.Value), false);
                Line(2, L("手柄   开关轨迹", "Gamepad   Toggle"), PadName(s.TogglePad.Value));
                Line(3, L("手柄   重载配置", "Gamepad   Reload"), PadName(s.ReloadPad.Value));
                Line(4, L("恢复默认按键", "Reset shortcuts"));
                if (Capturing) rows[capturing].Value!.text = L("等待输入", "Listening") + "\n";
                break;
        }
        Line(Count - 1, L("返回", "Back"));
        Hint();
        static string Number(ConfigEntry<float> n) => n.Value.ToString("0.000", CultureInfo.InvariantCulture);
    }

    private void Hint()
    {
        if (!active) return;
        string text;
        if (hintOverride != null) text = hintOverride;
        else if (Capturing) text = capturing < 2
            ? L("按下新键，退格键清除，Esc 取消", "Press a key. Backspace clears. Esc cancels.")
            : L("短按或长按手柄按键，Esc 或暂停键取消", "Tap or hold a gamepad button. Esc or Pause cancels.");
        else if (selected == Count - 1) text = L("更改已自动保存", "Changes are saved automatically.");
        else if (page == Page.Color) text = "#" + ColorUtility.ToHtmlStringRGB(Settings.Tint) +
            L("     左右微调，确认增加 10", "     Left / right to fine-tune. Confirm adds 10.");
        else if (page == Page.Controls) text = selected switch
        {
            0 or 1 => L("确认后按下新键，退格键清除", "Confirm to rebind. Backspace clears a binding."),
            2 or 3 => L("左右选择，确认录入。长按 0.65 秒。请避开游戏常用键。", "Left / right to choose or confirm to record. Hold for 0.65 s. Avoid game actions."),
            _ => L("只重置本 Mod 的按键", "Reset only this mod's shortcuts.")
        };
        else text = selected switch
        {
            0 => L("仅控制实战显示，上方预览始终可用", "The preview stays visible even when paths are off."),
            1 => L("左右切换预设，确认自定义 RGB", "Left / right for presets. Confirm to edit RGB."),
            4 => L("设为 0 即可隐藏反弹点", "Set to zero to hide the bounce markers."),
            7 => L("更改键盘与手柄的开关、重载按键", "Change toggle and reload shortcuts for keyboard and gamepad."),
            8 => L("恢复颜色、线条和反弹点设置", "Reset colour, line style and bounce markers."),
            _ => L("左右调整，自动保存", "Adjust with left / right. Changes save automatically.")
        };
        hint.text = text + "\n";
    }

    private void Notice(string message, float duration = 2.6f)
    {
        hintOverride = message;
        retry = Time.unscaledTime + duration;
        Hint();
    }

    private static void Step(ConfigEntry<float> entry, int direction, float amount)
    {
        // The ConfigEntry's AcceptableValueRange also clamps values edited on disk.
        entry.Value = Mathf.Round((entry.Value + direction * amount) * 1000) / 1000;
    }

    internal void Adjust(int index, int delta)
    {
        if (!active || Capturing || ignoreFrame == Time.frameCount) return;
        hintOverride = null;
        var s = Settings;
        if (page == Page.Color)
        {
            Color32 c = s.Tint;
            int value = Mathf.Clamp(c[index] + delta, 0, 255);
            c[index] = (byte)value;
            s.Color.Value = "#" + ColorUtility.ToHtmlStringRGB(c);
        }
        else if (page == Page.Appearance)
        {
            switch (index)
            {
                case 0: s.Enabled.Value = !s.Enabled.Value; break;
                case 1:
                    int i = Array.IndexOf(palette, "#" + ColorUtility.ToHtmlStringRGB(s.Tint));
                    if (i < 0) i = delta > 0 ? -1 : 0;
                    s.Color.Value = palette[(i + delta + palette.Length) % palette.Length];
                    break;
                case 2: Step(s.Opacity, delta, .01f); break;
                case 3: Step(s.Width, delta, .005f); break;
                case 4: Step(s.DotRadius, delta, .005f); break;
                case 5: Step(s.Dash, delta, .01f); break;
                case 6: Step(s.Gap, delta, .01f); break;
                default: return;
            }
        }
        else if (index == 2 || index == 3) CyclePad(index, delta);
        else return;
        if (ui.uiAudioPlayer) ui.uiAudioPlayer.PlaySlider();
        Render();
    }

    internal void Submit(int index)
    {
        if (ignoreFrame == Time.frameCount || Capturing) return;
        if (index < 0) { if (!active) Show(); return; }
        if (!active) return;
        if (index == Count - 1) { Cancel(index); return; }
        if (ui.uiAudioPlayer) ui.uiAudioPlayer.PlaySubmit();
        if (page == Page.Color) { Adjust(index, 10); return; }
        if (page == Page.Appearance && index == 1) { PageTo(Page.Color, 0); return; }
        if (page == Page.Appearance && index == 7) { PageTo(Page.Controls, 0); return; }
        if (index == Count - 2)
        {
            if (resetRow != index || selected != index || hintOverride == null || Time.unscaledTime > retry)
            {
                resetRow = index;
                Notice(L("再次确认以恢复默认值", "Confirm again to restore defaults."));
                return;
            }
            Restore();
            return;
        }
        if (page == Page.Controls) StartCapture(index);
        else Adjust(index, 1);
    }

    private void Restore()
    {
        var s = Settings;
        resetRow = -1;
        if (page == Page.Controls)
        {
            Reset(s.ToggleKey); Reset(s.ReloadKey); Reset(s.TogglePad); Reset(s.ReloadPad);
        }
        else
        {
            Reset(s.Color); Reset(s.Opacity); Reset(s.Width); Reset(s.DotRadius); Reset(s.Dash); Reset(s.Gap);
        }
        Render();
        Notice(L("已恢复默认值", "Defaults restored."));
        static void Reset<T>(ConfigEntry<T> e) => e.Value = (T)e.DefaultValue;
    }
}
