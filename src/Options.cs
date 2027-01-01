using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ConchTrajectory;

internal sealed class Options
{
    internal readonly ConfigEntry<bool> Enabled, LogEvents;
    internal readonly ConfigEntry<Key> ToggleKey, ReloadKey;
    internal readonly ConfigEntry<PadBinding> TogglePad, ReloadPad;
    internal readonly ConfigEntry<string> Color;
    internal readonly ConfigEntry<float> Opacity, Width, Dash, Gap, DotRadius, Refresh, Range;
    internal readonly ConfigEntry<int> MaxTurns;

    internal Options(ConfigFile config)
    {
        Enabled = config.Bind("General", "Enabled", true, "Show predicted paths. 显示轨迹。");
        ToggleKey = config.Bind("General", "ToggleKey", Key.F8, "Toggle and save. 快捷开关。");
        ReloadKey = config.Bind("General", "ReloadKey", Key.F9, "Reload this configuration. 重新读取配置。");
        TogglePad = config.Bind("General", "TogglePad", PadBinding.L3, "Tap to toggle. None disables. 手柄开关，None 禁用。");
        ReloadPad = config.Bind("General", "ReloadPad", PadBinding.HoldL3, "Hold for 0.65 s to reload. 手柄重载，长按 0.65 秒。");
        Color = config.Bind("Appearance", "Color", "#85FFE1", "RGB color, #RRGGBB. 轨迹颜色。");
        Opacity = Number("Appearance", "Opacity", .68f, 0, 1, "Line opacity. 轨迹不透明度。");
        Width = Number("Appearance", "Width", .065f, .015f, .35f, "Stroke in world units. 线宽。");
        Dash = Number("Appearance", "Dash", .34f, .07f, 2f, "Dash length. 虚线实段长度。");
        Gap = Number("Appearance", "Gap", .20f, .05f, 2f, "Gap length. 虚线间距。");
        DotRadius = Number("Appearance", "DotRadius", .112f, 0, .45f, "Bounce marker radius. 反弹圆点半径，0 关闭。");
        Refresh = Number("Prediction", "Refresh", .1f, .016f, .5f, "Seconds between terrain refreshes. 地形重查间隔。");
        Range = Number("Prediction", "MaxLength", 110f, 2, 400, "Maximum path length per projectile. 路径长度上限。");
        MaxTurns = config.Bind("Prediction", "MaxTurns", Core.Route.Capacity,
            new ConfigDescription("Safety limit only. 性能保护上限，不代表游戏反弹次数。", new AcceptableValueRange<int>(0, Core.Route.Capacity)));
        LogEvents = config.Bind("Diagnostics", "LogEvents", false, "Log launch, direction and release details. 输出弹体日志。");

        ConfigEntry<float> Number(string section, string key, float value, float min, float max, string doc) =>
            config.Bind(section, key, value, new ConfigDescription(doc, new AcceptableValueRange<float>(min, max)));
    }

    internal Color Tint
    {
        get
        {
            if (!ColorUtility.TryParseHtmlString(Color.Value, out var value))
                value = new Color(.52f, 1f, .88f);
            value.a = Opacity.Value;
            return value;
        }
    }
}
