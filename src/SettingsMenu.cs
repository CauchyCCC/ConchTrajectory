using System;
using TeamCherry.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ConchTrajectory;

// This object belongs to one instance of NewPauseMenuScreen. We use Unity's explicit
// navigation, not the game's private MenuButtonList entries or a duplicate input module.
internal sealed partial class SettingsMenu : IDisposable
{
    private readonly Plugin plugin;
    private readonly UIManager ui;
    private readonly MenuScreen screen;
    private readonly PauseMenuButton options;
    private readonly Text source;
    private readonly CanvasGroup container;
    private readonly bool addedGroup;
    private LanguageCode language;
    private float originalAlpha;
    private bool originalRaycasts, originalInteractable;
    private bool restoreFocus;
    private readonly MenuRow entry;
    private Selectable? below;
    private RectTransform? panel;
    private Animator? flourish;
    private Text title = null!, hint = null!;
    private TrailSample sample = null!;
    private readonly MenuRow[] rows = new MenuRow[10];
    private readonly TrailSample[] swatches = new TrailSample[3];
    private InputHandler? pauseGuard;
    private int selected, ignoreFrame = -1;
    private bool chinese;
    private bool active;
    private bool rendering;
    private float retry;

    internal bool Open => active;
    internal bool Blocking => active || Time.frameCount == ignoreFrame;
    internal bool Alive => screen && entry && source && options && container && ui && ui.pauseMenuScreen == screen;
    private Options Settings => plugin.Settings;
    private EventSystem Events => ui.eventSystem ? ui.eventSystem : EventSystem.current;
    private string L(string zh, string en) => chinese ? zh : en;

    internal static SettingsMenu? Attach(Plugin plugin, UIManager ui)
    {
        var screen = ui.pauseMenuScreen;
        if (!screen || !screen.gameObject.activeInHierarchy) return null;
        foreach (var option in screen.GetComponentsInChildren<PauseMenuButton>(true))
        {
            if (option.pauseButtonType != PauseMenuButton.PauseButtonType.Options) continue;
            var label = option.GetComponentInChildren<Text>(true);
            var controls = option.transform.parent as RectTransform;
            if (!label || controls == null || !controls.parent || controls.parent.parent != screen.transform) break;
            return new SettingsMenu(plugin, ui, screen, option, label, controls);
        }
        return null;
    }

    private SettingsMenu(Plugin plugin, UIManager ui, MenuScreen screen, PauseMenuButton options,
        Text label, RectTransform controls)
    {
        this.plugin = plugin; this.ui = ui; this.screen = screen;
        this.options = options; source = label;
        var group = controls.parent.GetComponent<CanvasGroup>();
        addedGroup = !group;
        container = addedGroup ? controls.parent.gameObject.AddComponent<CanvasGroup>() : group!;
        entry = MenuRow.Create(controls, this, -1, 0, source.font);
        try
        {
            entry.transform.SetSiblingIndex(options.transform.GetSiblingIndex() + 1);
            var layout = entry.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = layout.minHeight = ((RectTransform)options.transform).rect.height;
            entry.Cursors(options);
            RefreshEntry();
            LayoutRebuilder.MarkLayoutForRebuild(controls);
        }
        catch
        {
            Object.Destroy(entry.gameObject);
            if (addedGroup) Object.Destroy(container);
            throw;
        }
    }

    private void RefreshEntry() => Localize(Language.CurrentLanguage());

    internal void Localize(LanguageCode lang)
    {
        language = lang;
        chinese = lang == LanguageCode.ZH || lang == LanguageCode.ZH_CN || lang == LanguageCode.ZH_TW ||
            lang == LanguageCode.ZH_HK || lang == LanguageCode.ZH_SG;
        entry.Label.text = L("弹道预测", "ConchTrajectory") + "\n";
        entry.Label.font = source.font;
        entry.Label.fontSize = source.fontSize;
        entry.Label.resizeTextMaxSize = source.fontSize;
        entry.Label.fontStyle = source.fontStyle;
        entry.Label.rectTransform.sizeDelta = new Vector2(Mathf.Clamp(entry.Label.preferredWidth + 16, 150, 830),
            Mathf.Max(75, source.fontSize * 1.5f));
        entry.PositionCursors(true);
        entry.DrawFocus(Events && Events.currentSelectedGameObject == entry.gameObject);
        if (active) Render();
    }

    // MenuButtonList rebuilds explicit neighbours on each enable. Only splice the two
    // links around our row, preserving other mods' existing buttons and disabled entries.
    private void Link()
    {
        var nav = options.navigation;
        if (nav.selectOnDown == entry) return;
        if (!nav.selectOnDown || nav.selectOnDown == options) return;
        below = nav.selectOnDown;
        entry.Link(options, below);
        nav.selectOnDown = entry; options.navigation = nav;
        var other = below.navigation;
        other.selectOnUp = entry; below.navigation = other;
        RefreshEntry();
    }

    internal void Tick()
    {
        if (!screen.gameObject.activeInHierarchy || !screen.enabled)
        {
            restoreFocus = false;
            if (active) Close(false);
            ReleasePause();
            return;
        }
        if (!active)
        {
            ReleasePause();
            Link();
            if (restoreFocus && Events && !Events.alreadySelecting && !ui.IsFadingMenu && entry.IsInteractable())
            {
                if (!Events.currentSelectedGameObject) Events.SetSelectedGameObject(entry.gameObject);
                if (ignoreFrame != Time.frameCount) restoreFocus = false;
            }
            if (language != Language.CurrentLanguage() || entry.Label.font != source.font ||
                entry.Label.fontSize != source.fontSize) RefreshEntry();
            return;
        }
        if (panel == null || !panel.gameObject.activeInHierarchy || !Events || ui.IsFadingMenu ||
            ui.uiState != GlobalEnums.UIState.PAUSED)
        {
            Close(false);
            ReleasePause();
            return;
        }
        GuardPause();
        if (pauseGuard && pauseGuard!.inputActions.Pause.WasPressed && ignoreFrame != Time.frameCount)
        {
            if (Capturing) StopCapture(null);
            else Cancel(selected);
            return;
        }
        FitPanel();
        if (Capturing)
        {
            if (!Events.alreadySelecting && Events.currentSelectedGameObject != rows[capturing].gameObject)
                Focus(capturing);
            Listen();
        }
        if (!Capturing && Time.unscaledTime > retry && hintOverride != null) { hintOverride = null; Hint(); }
        if (!Events.alreadySelecting && (!Events.currentSelectedGameObject ||
            !Events.currentSelectedGameObject.transform.IsChildOf(panel))) Focus(selected);
    }

    private void GuardPause()
    {
        // Esc/Start are also bound to unpause. Use the same temporary guard as the game's
        // modal screens and release only a guard we actually acquired.
        var gm = GameManager.SilentInstance;
        if (!gm || gm.ui != ui || ui.uiState != GlobalEnums.UIState.PAUSED) return;
        var handler = gm.inputHandler;
        if (handler && handler.PauseAllowed) { handler.PreventPause(); pauseGuard = handler; }
    }

    private void ReleasePause()
    {
        if (pauseGuard) pauseGuard!.AllowPause();
        pauseGuard = null;
    }

    private void Build()
    {
        var root = (RectTransform)screen.transform;
        panel = MenuArt.Rect(root, "ConchTrajectory Settings", 0, 0, 1500, 1400);
        panel.gameObject.SetActive(false);
        // Reuse the pause menu's existing dimmer. Keep the raycast surface transparent.
        var shade = MenuArt.Block(panel, "Input shield", Color.clear, 0, 0, 8000, 4000);
        shade.raycastTarget = true;
        var native = ui.gameOptionsMenuScreen;
        var heading = native ? native.transform.Find("Title")?.GetComponent<Text>() : null;
        var setting = native ? native.GetComponentInChildren<MenuOptionHorizontal>(true) : null;
        var caption = setting ? setting!.transform.Find("Menu Option Label")?.GetComponent<Text>() : null;
        var value = setting ? setting!.optionText : null;
        title = MenuArt.Label(panel, heading ? heading!.font : source.font, 0, 580, 1400, heading ? heading!.fontSize : 75);
        if (native && native.topFleur)
            flourish = MenuArt.Clone(native.topFleur, panel);
        sample = MenuArt.Rect(panel, "Preview", 0, 354, 1120, 156).gameObject.AddComponent<TrailSample>();
        sample.raycastTarget = false;
        sample.Settings = Settings.Original;
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i] = MenuRow.Create(panel, this, i, 0, caption ? caption!.font : source.font);
            row.Cursors(setting ? (MenuSelectable)setting! : options);
            if (caption) row.Label.resizeTextMaxSize = row.Label.fontSize = caption!.fontSize;
            if (value)
            {
                row.Value!.font = value!.font;
                row.Value.resizeTextMaxSize = row.Value.fontSize = value.fontSize;
            }
        }
        for (int i = 0; i < swatches.Length; i++)
        {
            var row = rows[StyleIndex(i)];
            var swatch = swatches[i] = MenuArt.Rect(row.transform, "Sample", 419, 0, 900, 160)
                .gameObject.AddComponent<TrailSample>();
            swatch.rectTransform.localScale = Vector3.one * .49f;
            swatch.Compact = true;
            swatch.raycastTarget = false;
            swatch.Settings = Style(i);
        }
        hint = MenuArt.Label(panel, value ? value!.font : source.font, 0, -688, 1510, 35);
        hint.color = new Color(.85f,.85f,.85f);
    }

    private void FitPanel()
    {
        var size = ((RectTransform)screen.transform).rect.size;
        var scale = Vector3.one * Mathf.Min(1f, Mathf.Min(size.x / 1550, size.y / 1400));
        if (panel!.localScale != scale) panel.localScale = scale;
    }

    private void Show()
    {
        if (active || !entry.IsInteractable() || ui.IsFadingMenu || !Events) return;
        try
        {
            RefreshEntry();
            if (!panel) Build();
            FitPanel();
            originalAlpha = container.alpha;
            originalRaycasts = container.blocksRaycasts;
            originalInteractable = container.interactable;
            active = true;
            restoreFocus = false;
            GuardPause();
            ignoreFrame = Time.frameCount;
            panel!.SetAsLastSibling();
            panel.gameObject.SetActive(true);
            MenuArt.Animate(flourish, true);
            container.alpha = 0;
            container.blocksRaycasts = container.interactable = false;
            PageTo(Page.Home, 0);
        }
        catch
        {
            Close(false);
            ReleasePause();
            if (panel) Object.Destroy(panel!.gameObject);
            panel = null;
            throw;
        }
    }

    private void Close(bool focus)
    {
        ignoreFrame = Time.frameCount;
        capturing = -1;
        device = null;
        if (panel) panel!.gameObject.SetActive(false);
        bool restore = active;
        active = false;
        if (restore && container)
        {
            container.alpha = originalAlpha;
            container.blocksRaycasts = originalRaycasts;
            container.interactable = originalInteractable;
        }
        restoreFocus = focus;
        if (focus && Events && entry && entry.isActiveAndEnabled)
        {
            Link();
            Events.SetSelectedGameObject(entry.gameObject);
        }
    }

    private void Focus(int index)
    {
        selected = index;
        Events.SetSelectedGameObject(rows[index].gameObject);
        Hint();
    }

    internal void Focused(MenuRow row)
    {
        if (rendering) return;
        resetRow = -1;
        if (ui.uiAudioPlayer) ui.uiAudioPlayer.PlaySelect();
        if (row.Index < 0 || !active || Capturing) return;
        selected = row.Index;
        hintOverride = null;
        Hint();
    }

    internal void Cancel(int index)
    {
        if (ignoreFrame == Time.frameCount) return;
        if (index < 0)
        {
            if (!active && options && options.isActiveAndEnabled) options.OnCancel(new BaseEventData(Events));
            return;
        }
        if (!active) return;
        if (Capturing)
        {
            if (capturing < 3 && Pad.FirstDown(Pad.Current) >= 0) StopCapture(null);
            return;
        }
        if (ui.uiAudioPlayer) ui.uiAudioPlayer.PlayCancel();
        if (page == Page.Home) Close(true);
        else if (page == Page.Color) PageTo(Page.Appearance, 0);
        else PageTo(Page.Home, page == Page.Controls ? 5 : StyleIndex(profile));
    }

    public void Dispose()
    {
        ReleasePause();
        if (active) Close(false);
        if (options && entry && options.navigation.selectOnDown == entry)
        {
            var nav = options.navigation; nav.selectOnDown = below; options.navigation = nav;
        }
        if (below && entry && below!.navigation.selectOnUp == entry)
        {
            var nav = below.navigation; nav.selectOnUp = options; below.navigation = nav;
        }
        if (entry) Object.Destroy(entry.gameObject);
        if (panel) Object.Destroy(panel!.gameObject);
        if (addedGroup && container) Object.Destroy(container);
    }
}
