using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Collections;
using System.Collections.Generic;
using BepInEx;
using HutongGames.PlayMaker;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ConchTrajectory.Lab;

// Only present in the separate lab profile. Never included in a release or installed in the Steam folder.
[BepInPlugin("local.silksong.conchtrajectory.lab", "ConchTrajectory Lab", "1.2.1")]
[BepInDependency(Plugin.Id)]
public sealed partial class Lab : BaseUnityPlugin
{
    private readonly List<GameObject> prefabs = new();
    private StreamWriter report = null!;
    private float started;
    private bool running;

    private void Awake()
    {
        if (!Application.isBatchMode || Array.IndexOf(Environment.GetCommandLineArgs(), "-ct-lab") < 0) return;
        if (string.Equals(Paths.BepInExRootPath, Path.Combine(Paths.GameRootPath, "BepInEx"), StringComparison.OrdinalIgnoreCase)) return;
        report = new StreamWriter(Path.Combine(Paths.BepInExRootPath, "lab.txt"), false, Encoding.UTF8) { AutoFlush = true };
        started = Time.realtimeSinceStartup;
        running = true;
        Write("START " + Application.version + " " + Application.unityVersion);
        StartCoroutine(Inspect());
    }

    private void Write(string line) => report.WriteLine(line);

    private void Update()
    {
        if (running && Time.realtimeSinceStartup - started > 180f) Finish(false, "timeout");
    }

    private void Finish(bool ok, string message)
    {
        if (!running) return;
        running = false;
        Write((ok ? "PASS " : "FAIL ") + message);
        report.Dispose();
        Application.Quit(ok ? 0 : 1);
    }

    private IEnumerator Inspect()
    {
        string lastScene = "";
        while (Time.realtimeSinceStartup - started < 75f)
        {
            yield return null;
            var scene = SceneManager.GetActiveScene().name;
            if (lastScene != scene) { lastScene = scene; Write("Scene " + scene); }
            if (scene == "Menu_Title" && GameCameras.SilentInstance && GameCameras.SilentInstance.mainCamera) break;
        }
        yield return null;
        if (SceneManager.GetActiveScene().name != "Menu_Title")
        {
            Finish(false, "title scene missing");
            yield break;
        }
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ct-aim") >= 0)
        {
            IEnumerator aim = AimCheck();
            while (true)
            {
                object next;
                try { if (!aim.MoveNext()) break; next = aim.Current; }
                catch (Exception ex) { Finish(false, ex.ToString()); yield break; }
                yield return next;
            }
            Finish(true, "tool aiming");
            yield break;
        }
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ct-menu") >= 0)
        {
            IEnumerator menu = MenuCheck();
            while (true)
            {
                object next;
                try { if (!menu.MoveNext()) break; next = menu.Current; }
                catch (Exception ex) { Finish(false, ex.ToString()); yield break; }
                yield return next;
            }
            Finish(true, "menu and controls");
            yield break;
        }
        try
        {
            foreach (var group in new[] { "areacoral", "areaarboriumareacoralareamemory", "areacoralareamemory" })
            {
                string filename = "localpoolprefabs_assets_" + group + ".bundle";
                string file = Path.Combine(Application.streamingAssetsPath, "aa/StandaloneWindows64", filename);
                var internalName = System.Text.RegularExpressions.Regex.Match(
                    Encoding.ASCII.GetString(File.ReadAllBytes(file)), @"[a-f0-9]{32}\.bundle").Value;
                Write($"Looking for {filename} ({internalName})");
                AssetBundle? bundle = null;
                foreach (var candidate in AssetBundle.GetAllLoadedAssetBundles())
                    if (candidate.name == filename || candidate.name == internalName) bundle = candidate;
                if (!bundle) bundle = AssetBundle.LoadFromFile(file);
                if (bundle == null) throw new Exception("Cannot open " + filename);
                string[] paths = bundle.GetAllAssetNames();
                Write($"Bundle {bundle.name} assets={paths.Length} first={(paths.Length > 0 ? paths[0] : "?")}");
                foreach (var path in paths)
                {
                    string name = Path.GetFileNameWithoutExtension(path);
                    if (!(name.StartsWith("Conch Projectile", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("Coral Flyer Throw Projectile", StringComparison.OrdinalIgnoreCase))) continue;
                    var prefab = bundle.LoadAsset<GameObject>(path);
                    Write("Asset " + prefab.name);
                    prefabs.Add(prefab);
                    var parent = new GameObject("Inactive inspection root");
                    parent.SetActive(false);
                    Describe(Instantiate(prefab, parent.transform));
                    Destroy(parent);
                }
            }
            if (prefabs.Count != 4) throw new Exception("Expected 4 prefabs, found " + prefabs.Count);
        }
        catch (Exception ex) { Finish(false, ex.ToString()); yield break; }
        bool survey = Array.IndexOf(Environment.GetCommandLineArgs(), "-ct-survey") >= 0;
        IEnumerator scenarios = survey ? Survey() : RunScenarios();
        while (true)
        {
            object next;
            try { if (!scenarios.MoveNext()) break; next = scenarios.Current; }
            catch (Exception ex) { Finish(false, ex.ToString()); yield break; }
            yield return next;
        }
        Finish(true, survey ? "completed room survey" : $"inspected {prefabs.Count} prefabs and completed all Unity test cases");
    }

    private void Describe(GameObject go)
    {
        Write($"GameObject {go.name} active={go.activeSelf} layer={go.layer} scale={go.transform.localScale}");
        foreach (var c in go.GetComponentsInChildren<Component>(true))
        {
            if (!c) { Write("NULL component"); continue; }
            Write("  " + c.gameObject.name + " " + c.GetType().Name + " layer=" + c.gameObject.layer);
            if (c is Collider2D shape)
            {
                Write($"    trigger={shape.isTrigger} offset={shape.offset} enabled={shape.enabled}");
                if (shape is BoxCollider2D b) Write($"    size={b.size} radius={b.edgeRadius}");
                if (shape is CircleCollider2D d) Write($"    radius={d.radius}");
            }
            if (c is Rigidbody2D body) Write($"    type={body.bodyType} gravity={body.gravityScale} mode={body.collisionDetectionMode} interpolation={body.interpolation}");
            if (c is PlayMakerFSM fsm)
            {
                Write($"  FSM {fsm.FsmName} start={fsm.Fsm.StartState} template={fsm.UsesTemplate}");
                var vars = fsm.FsmVariables;
                foreach (var v in vars.IntVariables) Write($"    int {v.Name}={v.Value}");
                foreach (var v in vars.FloatVariables) Write($"    float {v.Name}={v.Value}");
                foreach (var v in vars.BoolVariables) Write($"    bool {v.Name}={v.Value}");
                foreach (var v in vars.Vector2Variables) Write($"    vec {v.Name}={v.Value}");
                foreach (var t in fsm.FsmGlobalTransitions) Write($"    GLOBAL {t.EventName} -> {t.ToState}");
                fsm.Fsm.InitData();
                foreach (var state in fsm.FsmStates)
                {
                    var text = new StringBuilder("    [" + state.Name + "]");
                    foreach (var t in state.Transitions) text.Append($" {t.EventName}=>{t.ToState}");
                    Write(text.ToString());
                    foreach (var action in state.Actions)
                    {
                        if (action == null || !action.Enabled) continue;
                        text = new StringBuilder("       " + action.GetType().Name);
                        foreach (var field in action.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
                        {
                            var o = field.GetValue(action);
                            if (o == null || o is FsmOwnerDefault) continue;
                            if (o is FsmBool[] checks) o = string.Join("+", Array.ConvertAll(checks, b => b.Name));
                            if (o is NamedVariable v) o = v.UseVariable ? "$" + v.Name : v.RawValue;
                            if (o is FsmEvent evt) o = evt.Name;
                            if (o != null && !(o is UnityEngine.Object) && !(o is Array)) text.Append($" {field.Name}={o}");
                        }
                        Write(text.ToString());
                    }
                }
            }
        }
    }
}
