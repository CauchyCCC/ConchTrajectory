using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ConchTrajectory.Lab;

public sealed partial class Lab
{
    private static GameObject Wall(Transform parent, string name, Vector2 position, Vector2 size, float angle = 0)
    {
        var go = new GameObject(name) { layer = 8 };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(0, 0, angle);
        go.AddComponent<BoxCollider2D>().size = size;
        return go;
    }

    private IEnumerator RunScenarios()
    {
        var cameras = GameCameras.SilentInstance;
        var plugin = Plugin.Instance ?? throw new Exception("Missing production plugin");
        if (!cameras || !cameras.mainCamera) throw new Exception("No game camera");
        Vector2 center = cameras.mainCamera.transform.position;
        foreach (var key in new[] { "CONCH_SHOOTER", "CONCH_SHOOTER_HEAVY", "CONCH_DRILLER", "CONCH_DRILLER_GIANT", "FLYER_THROW" })
            Write($"JOURNAL {key} = {TeamCherry.Localization.Language.Get("NAME_CORAL_" + key, "Journal")}");
        var main = cameras.mainCamera;
        Write($"CAMERA ortho={main.orthographic} z={main.transform.position.z} size={main.orthographicSize} mask={main.cullingMask} znear={main.nearClipPlane} zfar={main.farClipPlane}");
        Write($"LAB scene={SceneManager.GetActiveScene().name} camera={center} fixed={Time.fixedDeltaTime} scale={Time.timeScale} defaultContactOffset={Physics2D.defaultContactOffset} triggers={Physics2D.queriesHitTriggers} startsInside={Physics2D.queriesStartInColliders}");
        if (SceneManager.GetActiveScene().name.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) < 0)
            throw new Exception("Will only run in a menu");
        var root = new GameObject("CT lab terrain");
        root.transform.position = center;
        Wall(root.transform, "Floor", new Vector2(0, -4), new Vector2(16, 1));
        Wall(root.transform, "Roof", new Vector2(0, 4), new Vector2(16, 1));
        Wall(root.transform, "Left", new Vector2(-7, 0), new Vector2(1, 10));
        Wall(root.transform, "Right", new Vector2(7, 0), new Vector2(1, 10));
        var now = new WaitForFixedUpdate();
        yield return now;
        int count = 0;
        foreach (var spec in new[]
        {
            ("Conch Projectile", "", "Driznit", 2),
            ("Conch Projectile Heavy", "", "Driznarga", 2),
            ("Conch Projectile Heavy BT", "", "Driznarga BT", 2),
            ("Conch Projectile", "EXTEND BOUNCES", "Great Conchflies", 5),
            ("Conch Projectile Heavy", "EXTEND BOUNCES SLIGHTLY", "Raging Conchfly", 4)
        })
        {
            var p = prefabs.Find(x => x.name == spec.Item1);
            if (!p || !p.GetComponent<ConchProjectileCollision>()) throw new Exception("Missing " + spec.Item1);
            Write($"CASE {spec.Item3} preset={spec.Item2}");
            var obj = Instantiate(p, (Vector3)(center + new Vector2(-2.5f, -1)), Quaternion.identity, root.transform);
            var control = PlayMakerFSM.FindFsmOnGameObject(obj, "Control");
            var body = obj.GetComponent<Rigidbody2D>();
            var bounds = obj.GetComponent<BoxCollider2D>();
            var v = control.FsmVariables;
            yield return null;
            Write($"SPAWN {obj.name} state={control.ActiveStateName} active={obj.activeInHierarchy}");
            if (spec.Item2.Length > 0) control.SendEvent(spec.Item2);
            control.SendEvent("UR");
            if (v.FindFsmInt("Bounce Min").Value != spec.Item4) throw new Exception("Unexpected preset");
            string old = "";
            int turns = 0;
            bool captured = false;
            int id = obj.GetComponent<ConchProjectileCollision>().GetInstanceID();
            Vector2 prediction = default;
            bool predicted = false;
            Vector2[]? initial = null;
            int actual = 0;
            float peak = 0;
            bool ended = false;
            for (int step = 0; step < 200 && obj && obj.activeInHierarchy; step++)
            {
                if (old != control.ActiveStateName || step < 3)
                {
                    if (predicted && old != control.ActiveStateName)
                    {
                        float delta = Vector2.Distance(prediction, body.position);
                        float fromStart = initial != null && actual < initial.Length ? Vector2.Distance(initial[actual], body.position) : -1;
                        Write($"DELTA expected={prediction - center} measured={body.position - center} error={delta:F5} frozen={fromStart:F5}");
                        peak = Mathf.Max(peak, delta, fromStart);
                        actual++;
                        predicted = false;
                    }
                    old = control.ActiveStateName;
                    Write($"MOTION {step} {old} pos={body.position - center} v={body.linearVelocity} size={bounds.bounds.size} angle={body.rotation} timer={v.FindFsmFloat("Life Timer").Value:F4} min={v.FindFsmInt("Bounce Min").Value}");
                    if (step >= 3) turns++;
                }
                if (old.StartsWith("Break") || old == "Recycle") { ended = true; break; }
                if (!predicted && plugin.Live.TryGetValue(id, out var entry) && !entry.Dirty && entry.Path.Count > 1)
                {
                    prediction = entry.Path.Points[1].Unity();
                    predicted = true;
                    var path = entry.Path;
                    var log = $"PATH {path.Reason} {path.Count} ";
                    for (int i = 0; i < path.Count; ++i)
                        log += (path.Points[i].Unity() - center).ToString("F3") + " " + path.Turns[i] + " ";
                    Write(log);
                    if (!captured)
                    {
                        if (path.Count < 4 || path.Reason != Core.End.Break) throw new Exception("Missing multi-bounce path");
                        initial = new Vector2[path.Count - 1];
                        for (int i = 1; i < path.Count; ++i) initial[i-1] = path.Points[i].Unity();
                        if (plugin.Drawing == null || !plugin.Drawing.Visible) throw new Exception("No visible overlay");
                        Write($"DRAW mesh={plugin.Drawing.Mesh.vertexCount} shader={plugin.Drawing.Material.shader.name}");
                        if (count == 0) Capture(plugin.Drawing, center);
                        captured = true;
                    }
                }
                yield return now;
            }
            if (obj) Destroy(obj);
            yield return null;
            if (turns == 0 || !captured) throw new Exception("No movement or drawing observed for " + p.name);
            Write($"SERIES {spec.Item3} frozenCount={initial?.Length} observed={actual} peak={peak:F5} break={ended}");
            if (peak > .06f || !ended || initial?.Length != actual) throw new Exception("Rectangle contact mismatch");
            if (plugin.Live.Count != 0 || (plugin.Drawing?.Visible ?? false)) throw new Exception("Stale trajectory");
            count++;
        }
        if (count != 5) throw new Exception("Unexpected conch count");
        var fade = FadeScene(root.transform, center, plugin);
        while (fade.MoveNext()) yield return fade.Current;
        var extra = MoreCases(root, center, plugin);
        while (extra.MoveNext()) yield return extra.Current;
        if (root) Destroy(root);
        yield return null;
    }
}
