using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[assembly: InternalsVisibleTo("ConchTrajectory.Lab")]

namespace ConchTrajectory;

[BepInPlugin(Id, "ConchTrajectory", "1.1.0")]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Id = "local.silksong.conchtrajectory";
    internal static Plugin? Instance { get; private set; }
    internal readonly Dictionary<int, Projectile> Live = new();
    internal Options Settings { get; private set; } = null!;
    internal Overlay? Drawing { get; private set; }
    private readonly Stack<Projectile> pool = new();
    private readonly List<int> expired = new();
    private readonly Terrain terrain = new();
    private readonly Harmony harmony = new Harmony(Id);
    private float retryAt;
    private int errors;
    private bool legacyUnavailable;
    private readonly PadShortcuts pad = new();
    internal SettingsMenu? Menu { get; private set; }
    private float nextMenuAttempt;

    private void Awake()
    {
        Settings = new Options(Config);
        try
        {
            harmony.PatchAll(typeof(Plugin));
            Instance = this;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            SceneManager.activeSceneChanged += OnSceneChange;
            Config.SettingChanged += OnConfiguration;
            Logger.LogInfo($"Ready. Unity {Application.unityVersion}, game {Application.version}. Toggle={Settings.ToggleKey.Value} Enabled={Settings.Enabled.Value}");
        }
        catch (Exception ex)
        {
            Logger.LogError(ex);
            Instance = null;
            harmony.UnpatchSelf();
        }
    }

    // These hooks are observers. No prefixes, argument changes, replacement events or physics writes.
    [HarmonyPostfix, HarmonyPatch(typeof(ConchProjectileCollision), nameof(ConchProjectileCollision.SetDirection))]
    private static void Observe(ConchProjectileCollision __instance, Vector2 __0, PlayMakerFSM ___control,
        Collider2D ___collider2D, Rigidbody2D ___rigidbody2D, ProjectileVelocityManager ___projectileVelocityManager, int ___layerMask)
    {
        var plugin = Instance;
        if (plugin == null) return;
        try
        {
            if (!__instance || !___collider2D || !___rigidbody2D) return;
            int id = __instance.GetInstanceID();
            if (!plugin.Live.TryGetValue(id, out var entry))
            {
                entry = plugin.pool.Count != 0 ? plugin.pool.Pop() : new Projectile();
                entry.Bind(__instance, ___control, ___collider2D, ___rigidbody2D, ___projectileVelocityManager);
                plugin.Live.Add(id, entry);
            }
            entry.Launch(__0, ___layerMask);
        }
        catch (Exception ex) { plugin.Warn(ex); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ConchProjectileCollision), nameof(ConchProjectileCollision.StateExited))]
    private static void Exited(ConchProjectileCollision __instance)
    {
        try
        {
            if (Instance != null && Instance.Live.TryGetValue(__instance.GetInstanceID(), out var entry))
                entry.Active = false; // A subsequent SetDirection may reactivate it within the same physics tick.
        }
        catch (Exception ex) { Instance?.Warn(ex); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ConchProjectileCollision), "CheckCollision")]
    private static void ContactResolved(ConchProjectileCollision __instance, Collider2D ___previousCollider, Vector2 ___previousNormal)
    {
        try
        {
            if (Instance != null && Instance.Live.TryGetValue(__instance.GetInstanceID(), out var entry))
                entry.NoteContact(___previousCollider, ___previousNormal);
        }
        catch (Exception ex) { Instance?.Warn(ex); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(ConchProjectileCollision), "OnDisable")]
    private static void Disabled(ConchProjectileCollision __instance)
    {
        try { Instance?.Remove(__instance.GetInstanceID()); }
        catch (Exception ex) { Instance?.Warn(ex); }
    }

    private void Remove(int id)
    {
        if (!Live.TryGetValue(id, out var item)) return;
        Live.Remove(id);
        item.Clear();
        if (pool.Count < 64) pool.Push(item);
        if (Live.Count == 0)
        {
            terrain.Release();
            Drawing?.Hide();
        }
        if (Settings.LogEvents.Value) Logger.LogInfo($"Release {id}");
    }

    private void Warn(Exception ex)
    {
        if (errors++ < 6) Logger.LogWarning(ex);
    }

    private void OnConfiguration(object sender, EventArgs args)
    {
        foreach (var pair in Live) pair.Value.Dirty = true;
        if (!Settings.Enabled.Value) Drawing?.Hide();
    }

    private bool Pressed(Key key)
    {
        if (key == Key.None) return false;
        var keyboard = Keyboard.current;
        if (keyboard != null) return keyboard[key]?.wasPressedThisFrame == true;
        if (legacyUnavailable) return false;
        try
        {
            if (key >= Key.F1 && key <= Key.F15) return Input.GetKeyDown(KeyCode.F1 + (key - Key.F1));
            return Enum.TryParse(key.ToString(), true, out KeyCode code) && Input.GetKeyDown(code);
        }
        catch (InvalidOperationException) { legacyUnavailable = true; return false; }
    }

    private void UpdateControls()
    {
        if (Instance == null) return;
        var gm = GameManager.SilentInstance;
        var ui = gm ? gm.ui : null;
        try
        {
            if (Menu != null && !Menu.Alive) { Menu.Dispose(); Menu = null; }
            if (Menu == null && ui && ui!.pauseMenuScreen && ui.pauseMenuScreen.gameObject.activeInHierarchy &&
                Time.unscaledTime >= nextMenuAttempt)
            {
                nextMenuAttempt = Time.unscaledTime + 1;
                Menu = SettingsMenu.Attach(this, ui);
            }
            Menu?.Tick();
        }
        catch (Exception ex)
        {
            Warn(ex);
            Menu?.Dispose(); Menu = null;
            nextMenuAttempt = Time.unscaledTime + 5;
        }
        // A custom binding can also be used for menu navigation. Do not trigger it
        // while navigating the title screen, pausing, remapping or leaving a menu.
        if (!Application.isFocused || Menu?.Blocking == true || !ui ||
            ui!.uiState != GlobalEnums.UIState.PLAYING ||
            (ui.pauseMenuScreen && ui.pauseMenuScreen.gameObject.activeInHierarchy))
        {
            pad.Reset();
            return;
        }
        CheckShortcuts(Pad.Current, Time.unscaledTime);
    }

    internal void CheckShortcuts(object? gamepad = null, float now = 0)
    {
        try
        {
            var action = pad.Poll(gamepad, now, Settings.TogglePad.Value, Settings.ReloadPad.Value);
            if (action == Command.Toggle || Pressed(Settings.ToggleKey.Value))
            {
                Settings.Enabled.Value = !Settings.Enabled.Value;
                Logger.LogInfo($"Trajectories enabled={Settings.Enabled.Value}");
            }
            else if (action == Command.Reload || Pressed(Settings.ReloadKey.Value))
            {
                Config.Reload();
                OnConfiguration(this, EventArgs.Empty);
                Logger.LogInfo("Configuration reloaded.");
            }
        }
        catch (Exception ex) { Warn(ex); }
    }

    private void LateUpdate()
    {
        UpdateControls();
        if (Live.Count == 0) return;
        try
        {
            var cameras = GameCameras.SilentInstance;
            var camera = cameras ? cameras.mainCamera : Camera.main;
            bool draw = Settings.Enabled.Value && Time.unscaledTime >= retryAt;
            if (draw)
            {
                Drawing ??= new Overlay(Settings);
                Drawing.Begin();
            }
            expired.Clear();
            foreach (var pair in Live)
            {
                var item = pair.Value;
                try
                {
                    if (!item.Alive)
                    {
                        expired.Add(pair.Key);
                        continue;
                    }
                    if (item.Report && Settings.LogEvents.Value) Logger.LogInfo(item.Describe());
                    item.Report = false;
                    if (!draw) continue;
                    item.Predict(terrain, Settings, camera);
                    item.Draw(Drawing!);
                }
                catch (Exception ex) { expired.Add(pair.Key); Warn(ex); }
            }
            foreach (int id in expired) Remove(id);
            if (draw) Drawing!.Submit(camera);
            else Drawing?.Hide();
        }
        catch (Exception ex)
        {
            Drawing?.Hide();
            retryAt = Time.unscaledTime + 2f;
            Warn(ex);
        }
    }

    private void OnSceneUnloaded(Scene scene)
    {
        expired.Clear();
        foreach (var pair in Live)
            if (!pair.Value.Source || pair.Value.Source.gameObject.scene == scene) expired.Add(pair.Key);
        foreach (int id in expired) Remove(id);
        if (expired.Count > 0) Drawing?.Hide();
    }

    private void OnSceneChange(Scene oldScene, Scene newScene)
    {
        // Pooled projectiles may live in DontDestroyOnLoad instead of the room they came from.
        expired.Clear();
        foreach (var pair in Live)
            if (pair.Value.LaunchScene == oldScene.handle) expired.Add(pair.Key);
        foreach (int id in expired) Remove(id);
        if (expired.Count > 0) Drawing?.Hide();
    }

    private void OnDisable()
    {
        Menu?.Dispose(); Menu = null;
        pad.Reset();
        Drawing?.Hide();
    }

    private void OnDestroy()
    {
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        SceneManager.activeSceneChanged -= OnSceneChange;
        Config.SettingChanged -= OnConfiguration;
        Instance = null;
        harmony.UnpatchSelf();
        Drawing?.Dispose();
        Live.Clear(); pool.Clear();
    }
}
