using System;
using System.Globalization;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ConchTrajectory;

internal sealed partial class SettingsMenu
{
    private enum Page { Home, Appearance, Color, Controls }
    private int profile;
    private Page page;
    private string? hintOverride;
    private int resetRow = -1;
    private static readonly string[] palette =
    {
        "#85FFE1", "#9BDCFF", "#BBADFF", "#FF9FD5", "#FF8376", "#FFB75C", "#FFF284", "#B0FF88", "#FFFFFF"
    };
    private int Count => page switch
    {
        Page.Home => 7, Page.Color => 4,
        Page.Appearance when profile == 0 => 9,
        Page.Appearance when profile == 1 => 10,
        _ => 8
    };

    private static int StyleIndex(int id) => id == 2 ? 4 : id + 1;
    private StrokeStyle Style(int id) => id == 0 ? Settings.Original : id == 1 ? Settings.Returned : Settings.Cutter;
    private string ProfileName(int id) => id == 0 ? L("原始轨迹", "Original paths") :
        id == 1 ? L("弹回轨迹", "Deflected paths") : L("螺切刃轨迹", "Conchcutter paths");
    private string OnOff(bool value) => value ? L("开启", "On") : L("关闭", "Off");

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
            sample.Settings = Style(profile);
            sample.gameObject.SetActive(page == Page.Appearance || page == Page.Color);
            foreach (var swatch in swatches) swatch.gameObject.SetActive(page == Page.Home);
            float step = page == Page.Appearance ? (count == 10 ? 84 : count == 9 ? 95 : 110) : page == Page.Color ? 122 : 116;
            float start = page == Page.Appearance ? 232 : page == Page.Color ? 192 : 340;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                row.gameObject.SetActive(i < count);
                if (i >= count) continue;
                float y = i == count - 1 ? -570 : i == count - 2 && page != Page.Color ?
                    (page == Page.Home ? -326 : -448) : start - i * step;
                if (page == Page.Home && i is 3 or 4) y -= 48;
                ((RectTransform)row.transform).anchoredPosition = new Vector2(0, y);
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
        var s = Style(profile);
        sample.SetVerticesDirty();
        switch (page)
        {
            case Page.Home:
                title.text = L("弹道预测", "ConchTrajectory") + "\n";
                Line(0, L("敌方弹道", "Enemy paths"), OnOff(Settings.Enabled.Value));
                Line(3, L("螺切刃瞄准", "Conchcutter aim"), OnOff(Settings.AimEnabled.Value));
                for (int i = 0; i < swatches.Length; i++)
                {
                    swatches[i].SetVerticesDirty();
                    Line(StyleIndex(i), ProfileName(i), Style(i).Opacity.Value <= 0 ? "0%" : "", false);
                }
                Line(5, L("快捷键设置", "Shortcuts"));
                break;
            case Page.Appearance:
                title.text = ProfileName(profile) + "\n";
                Line(0, L("轨迹颜色", "Colour"), "#" + ColorUtility.ToHtmlStringRGB(s.Tint));
                Line(1, L("不透明度", "Opacity"), Mathf.RoundToInt(s.Opacity.Value * 100) + "%");
                Line(2, L("线宽", "Line width"), Number(s.Width));
                Line(3, L("反弹点半径", "Bounce radius"), Number(s.DotRadius));
                Line(4, L("虚线长度", "Dash length"), Number(s.Dash));
                Line(5, L("虚线间距", "Gap length"), Number(s.Gap));
                if (s.FadeStrength != null) Line(6, L("远端渐淡", "Distance fade"), Mathf.RoundToInt(s.Fade * 100) + "%");
                if (profile == 1) Line(7, L("复制原始轨迹外观", "Copy original style"));
                Line(Count - 2, L("恢复默认外观", "Reset appearance"));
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
                Line(0, L("键盘   螺切刃瞄准", "Keyboard   Aim"), KeyName(Settings.AimKey.Value), false);
                Line(1, L("键盘   敌方弹道", "Keyboard   Paths"), KeyName(Settings.ToggleKey.Value), false);
                Line(2, L("键盘   重载配置", "Keyboard   Reload"), KeyName(Settings.ReloadKey.Value), false);
                Line(3, L("手柄   螺切刃瞄准", "Gamepad   Aim"), PadName(Settings.AimPad.Value));
                Line(4, L("手柄   敌方弹道", "Gamepad   Paths"), PadName(Settings.TogglePad.Value));
                Line(5, L("手柄   重载配置", "Gamepad   Reload"), PadName(Settings.ReloadPad.Value));
                Line(6, L("恢复默认按键", "Reset shortcuts"));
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
        else if (Capturing) text = capturing < 3
            ? L("按下新键，退格键清除，Esc 取消", "Press a key. Backspace clears. Esc cancels.")
            : L("单击、双击或长按手柄按键，暂停键取消", "Tap, double-tap or hold a button. Pause cancels.");
        else if (selected == Count - 1) text = L("更改已自动保存", "Changes are saved automatically.");
        else if (page == Page.Color) text = "#" + ColorUtility.ToHtmlStringRGB(Style(profile).Tint) +
            L("     左右微调，确认增加 10", "     Left / right to fine-tune. Confirm adds 10.");
        else if (page == Page.Controls) text = selected switch
        {
            < 3 => L("确认后按下新键，退格键清除", "Confirm to rebind. Backspace clears a binding."),
            < 6 => L("左右选择，确认录入。双击间隔 0.28 秒，长按 0.65 秒。", "Choose or confirm to record. Double tap within 0.28 s. Hold for 0.65 s."),
            _ => L("只重置本 Mod 的按键", "Reset only this mod's shortcuts.")
        };
        else if (page == Page.Home) text = selected switch
        {
            0 => L("控制原始与弹回轨迹，不影响螺切刃瞄准", "Show original and deflected shells independently of aim."),
            1 => L("按确认调整敌人发射的钻头轨迹", "Confirm to customise the original path."),
            2 => L("弹回的钻头仍可伤到自己，按确认调整外观", "Deflected shells can still hurt you. Confirm to edit."),
            3 => L("装备螺切刃后，开启即可持续预瞄", "Equip the Conchcutter and turn this on to keep aiming."),
            4 => L("按确认调整螺切刃预瞄和飞行轨迹", "Confirm to customise aim and flight paths."),
            _ => L("修改键盘和手柄绑定", "Edit keyboard and gamepad bindings.")
        };
        else text = selected switch
        {
            0 => L("左右切换预设，确认自定义 RGB", "Left / right for presets. Confirm to edit RGB."),
            3 => L("设为 0 即可隐藏反弹点", "Set to zero to hide the bounce markers."),
            6 when profile != 2 => L("越远越淡，设为 0% 可保持整条轨迹一样亮", "Fade along the path. Set to 0% for uniform opacity."),
            7 when profile == 1 => L("只复制当前外观，之后可以单独调整", "Copy once. Changes stay independent."),
            _ when selected == Count - 2 => L("仅重置当前轨迹的外观", "Reset only this path style."),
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
        var s = Style(profile);
        if (page == Page.Home)
        {
            if (index == 0) Settings.Enabled.Value = !Settings.Enabled.Value;
            else if (index == 3) Settings.AimEnabled.Value = !Settings.AimEnabled.Value;
            else return;
        }
        else if (page == Page.Color)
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
                case 0:
                    int i = Array.IndexOf(palette, "#" + ColorUtility.ToHtmlStringRGB(s.Tint));
                    if (i < 0) i = delta > 0 ? -1 : 0;
                    s.Color.Value = palette[(i + delta + palette.Length) % palette.Length];
                    break;
                case 1: Step(s.Opacity, delta, .01f); break;
                case 2: Step(s.Width, delta, .005f); break;
                case 3: Step(s.DotRadius, delta, .005f); break;
                case 4: Step(s.Dash, delta, .01f); break;
                case 5: Step(s.Gap, delta, .01f); break;
                case 6 when s.FadeStrength != null: Step(s.FadeStrength, delta, .05f); break;
                default: return;
            }
        }
        else if (index >= 3 && index <= 5) CyclePad(index, delta);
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
        if (page == Page.Home)
        {
            if (index == 5) PageTo(Page.Controls, 0);
            else if (index == 0 || index == 3) Adjust(index, 1);
            else
            {
                profile = index == 1 ? 0 : index == 2 ? 1 : 2;
                PageTo(Page.Appearance, 0);
            }
            return;
        }
        if (page == Page.Appearance && index == 0) { PageTo(Page.Color, 0); return; }
        bool copy = page == Page.Appearance && profile == 1 && index == 7;
        if (index == Count - 2 || copy)
        {
            if (resetRow != index || selected != index || hintOverride == null || Time.unscaledTime > retry)
            {
                resetRow = index;
                Notice(copy ? L("再次确认以复制原始轨迹外观", "Confirm again to copy the original style.") :
                    L("再次确认以恢复默认值", "Confirm again to restore defaults."));
                return;
            }
            if (copy)
            {
                resetRow = -1;
                Settings.Returned.CopyFrom(Settings.Original);
                Render();
                Notice(L("已复制，可单独调整", "Style copied."));
            }
            else Restore();
            return;
        }
        if (page == Page.Controls) StartCapture(index);
        else Adjust(index, 1);
    }

    private void Restore()
    {
        var s = Style(profile);
        resetRow = -1;
        if (page == Page.Controls)
        {
            Reset(Settings.AimKey); Reset(Settings.ToggleKey); Reset(Settings.ReloadKey);
            Reset(Settings.AimPad); Reset(Settings.TogglePad); Reset(Settings.ReloadPad);
        }
        else
        {
            Reset(s.Color); Reset(s.Opacity); Reset(s.Width); Reset(s.DotRadius); Reset(s.Dash); Reset(s.Gap);
            if (s.FadeStrength != null) Reset(s.FadeStrength);
        }
        Render();
        Notice(L("已恢复默认值", "Defaults restored."));
        static void Reset<T>(ConfigEntry<T> e) => e.Value = (T)e.DefaultValue;
    }
}
