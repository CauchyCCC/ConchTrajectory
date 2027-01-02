using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ConchTrajectory;

internal sealed class Options
{
    internal readonly ConfigEntry<bool> Enabled, AimEnabled, LogEvents;
    internal readonly ConfigEntry<Key> ToggleKey, ReloadKey, AimKey;
    internal readonly ConfigEntry<PadBinding> TogglePad, ReloadPad, AimPad;
    internal readonly ConfigEntry<float> Refresh, Range;
    internal readonly ConfigEntry<int> MaxTurns;
    internal readonly StrokeStyle Original, Returned, Cutter;

    internal Options(ConfigFile config)
    {
        bool save = config.SaveOnConfigSet;
        config.SaveOnConfigSet = false;
        try
        {
            Enabled = config.Bind("General", "Enabled", true, "Enemy paths including deflections. 敌方原始与弹回轨迹。");
            AimEnabled = config.Bind("General", "AimEnabled", false, "Conchcutter aim and flight. 螺切刃预瞄与飞行轨迹。");
            ToggleKey = config.Bind("General", "ToggleKey", Key.F8, "Toggle enemy paths. 开关敌方弹道。");
            ReloadKey = config.Bind("General", "ReloadKey", Key.F9, "Reload this configuration. 重新读取配置。");
            AimKey = config.Bind("General", "AimKey", Key.F7, "Toggle Conchcutter aim. 开关螺切刃瞄准。");
            TogglePad = config.Bind("General", "TogglePad", PadBinding.DoubleL3, "Toggle enemy paths. Double = double tap. 手柄开关敌方弹道。");
            ReloadPad = config.Bind("General", "ReloadPad", PadBinding.HoldL3, "Reload. Hold = 0.65 s. 手柄重载。");
            AimPad = config.Bind("General", "AimPad", PadBinding.L3, "Toggle aim. None disables. 手柄开关瞄准。");
            Original = new StrokeStyle(config, "Appearance", canFade: true);
            Returned = new StrokeStyle(config, "Deflected", canFade: true);
            Cutter = new StrokeStyle(config, "Conchcutter", "#FFCA76");
            Refresh = BindFloat(config, "Prediction", "Refresh", .1f, .016f, .5f, "Seconds between terrain refreshes. 地形重查间隔。");
            Range = BindFloat(config, "Prediction", "MaxLength", 110f, 2, 400, "Maximum path length per projectile. 路径长度上限。");
            MaxTurns = config.Bind("Prediction", "MaxTurns", Core.Route.Capacity,
                new ConfigDescription("Safety limit only. 性能保护上限，不代表游戏反弹次数。", new AcceptableValueRange<int>(0, Core.Route.Capacity)));
            LogEvents = config.Bind("Diagnostics", "LogEvents", false, "Log launch, direction and release details. 输出弹体日志。");

            // Migrate once. A player's existing custom colour also applies to returned
            // shells until they deliberately edit one of the two independent profiles.
            var migrated = config.Bind("General", "SplitProfiles", false,
                "Internal migration marker. Keep true after upgrade. 升级标记，保持 true。");
            if (!migrated.Value)
            {
                Returned.CopyFrom(Original);
                if (TogglePad.Value == PadBinding.L3 && ReloadPad.Value == PadBinding.HoldL3)
                    TogglePad.Value = PadBinding.DoubleL3;
                if (AimPad.Value == TogglePad.Value || AimPad.Value == ReloadPad.Value)
                    AimPad.Value = PadBinding.None;
                if (AimKey.Value == ToggleKey.Value || AimKey.Value == ReloadKey.Value)
                    AimKey.Value = Key.None;
                migrated.Value = true;
            }
        }
        finally { config.SaveOnConfigSet = save; }
        if (save) config.Save();
    }

    internal static ConfigEntry<float> BindFloat(ConfigFile config, string section, string key, float value, float min, float max, string doc) =>
        config.Bind(section, key, value, new ConfigDescription(doc, new AcceptableValueRange<float>(min, max)));
}

internal sealed class StrokeStyle
{
    internal readonly ConfigEntry<string> Color;
    internal readonly ConfigEntry<float> Opacity, Width, Dash, Gap, DotRadius;
    internal readonly ConfigEntry<float>? FadeStrength;
    internal float Fade => FadeStrength?.Value ?? 0f;

    internal StrokeStyle(ConfigFile config, string section, string color = "#85FFE1", bool canFade = false)
    {
        Color = config.Bind(section, "Color", color, "RGB color, #RRGGBB. 轨迹颜色。");
        Opacity = Number("Opacity", .68f, 0, 1, "Line opacity. 轨迹不透明度。");
        Width = Number("Width", .065f, .015f, .35f, "Stroke in world units. 线宽。");
        Dash = Number("Dash", .34f, .07f, 2f, "Dash length. 虚线实段长度。");
        Gap = Number("Gap", .20f, .05f, 2f, "Gap length. 虚线间距。");
        DotRadius = Number("DotRadius", .112f, 0, .45f, "Bounce marker radius. 反弹圆点半径，0 关闭。");
        if (canFade)
            FadeStrength = Number("FadeStrength", Core.PathFade.DefaultStrength, 0, 1,
                "Far-path opacity reduction. 0 keeps uniform opacity. 远端渐淡强度，0 为均匀显示。");
        ConfigEntry<float> Number(string key, float value, float min, float max, string doc) =>
            Options.BindFloat(config, section, key, value, min, max, doc);
    }

    internal void CopyFrom(StrokeStyle other)
    {
        Color.Value = other.Color.Value;
        Opacity.Value = other.Opacity.Value;
        Width.Value = other.Width.Value;
        Dash.Value = other.Dash.Value;
        Gap.Value = other.Gap.Value;
        DotRadius.Value = other.DotRadius.Value;
        if (FadeStrength != null && other.FadeStrength != null) FadeStrength.Value = other.Fade;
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
