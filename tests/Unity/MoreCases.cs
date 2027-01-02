using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using ConchTrajectory.Core;

namespace ConchTrajectory.Lab;

public sealed partial class Lab
{
    private static void Check(bool success, string reason)
    {
        if (!success) throw new InvalidOperationException(reason);
    }

    private IEnumerator MoreCases(GameObject root, Vector2 center, Plugin plugin)
    {
        var clock = new WaitForFixedUpdate();
        var ordinary = prefabs.Find(x => x.name == "Conch Projectile");
        GameObject Spawn(float x, float y) => Instantiate(ordinary, (Vector3)(center + new Vector2(x, y)), Quaternion.identity, root.transform);
        PlayMakerFSM Fsm(GameObject o) => PlayMakerFSM.FindFsmOnGameObject(o, "Control");
        Projectile Track(GameObject o) => plugin.Live[o.GetComponent<ConchProjectileCollision>().GetInstanceID()];
        // A parry is the unmodified PlayMaker TINK event, with no edits to the projectile's velocity.
        var obj = Spawn(-1, 0);
        yield return null;
        var fsm = Fsm(obj);
        fsm.SendEvent("UR");
        yield return null;
        var track = Track(obj);
        var before = track.Path.Points[1];
        Check(before.X > center.x && !track.Returned && !track.IsCutter, "Initial direction and original style");
        var original = plugin.Settings.Original;
        var returned = plugin.Settings.Returned;
        Check(original.Tint == returned.Tint, "Default styles must match");
        returned.Color.Value = "#FF8376";
        returned.Opacity.Value = .42f;
        returned.Width.Value = .095f;
        fsm.SendEvent("TINK LEFT");
        yield return null;
        Check(fsm.ActiveStateName == "UL" && track.Path.Points[1].X < center.x, "TINK LEFT recompute");
        Check(track.Returned && plugin.ReturnedDrawing?.Visible == true && !plugin.Drawing!.Visible,
            $"TINK LEFT did not switch batches ({fsm.Fsm.LastTransition?.EventName})");
        var first = track.Path.Points[0];
        yield return clock;
        yield return null;
        var second = track.Path.Points[0];
        Check(second.X < first.X && second.Y > first.Y, "Passed path not trimmed");
        Write($"CHECK deflect=UR->UL trim={first.X - second.X:F3}");
        var view = GameCameras.SilentInstance.mainCamera;
        var overlay = plugin.ReturnedDrawing!;
        float maxLag = 0, maxStartError = 0;
        var rigidbody = obj.GetComponent<Rigidbody2D>();
        for (int k = 0; k < 8; ++k)
        {
            yield return null;
            track.Predict(new Terrain(), plugin.Settings, view);
            overlay.Begin();
            track.Draw(overlay);
            overlay.Submit(view);
            Vector2 shell = obj.transform.position;
            var verticesNow = overlay.Mesh.vertices;
            Vector2 stroke = (verticesNow[0] + verticesNow[1]) * .5f;
            maxLag = Mathf.Max(maxLag,Vector2.Distance(shell,rigidbody.position));
            maxStartError = Mathf.Max(maxStartError,Vector2.Distance(stroke,shell));
        }
        Write($"CHECK interpolation maxLag={maxLag:F5} startError={maxStartError:F5}");
        Check(maxStartError < .002f, "Mesh does not start at the visible shell");
        for (int k = 0; k < 32 && fsm.ActiveStateName == "UL"; ++k) yield return clock;
        yield return null;
        Check(fsm.ActiveStateName != "UL" && track.Returned && overlay.Visible, "Natural bounce lost deflection colour");
        fsm.SendEvent("PROJECTILE BREAK");
        yield return null;
        Check(plugin.Live.Count == 0 && !plugin.Drawing!.Visible && !overlay.Visible, "Break left a path");
        Destroy(obj);
        yield return null;

        // Exact and near corner. Both face probes can legitimately fire within a single tick.
        foreach (float x in new[] { 2f, 1.68f, 2.12f })
        {
            obj = Spawn(x, -1);
            yield return null;
            fsm = Fsm(obj);
            fsm.SendEvent("UR");
            yield return null;
            var route = Track(obj).Path;
            Vector2 expected = route.Points[1].Unity();
            var faces = route.Turns[1];
            for (int i = 0; i < 32 && fsm.ActiveStateName == "UR"; i++) yield return clock;
            var pos = obj.GetComponent<Rigidbody2D>().position;
            int remaining = fsm.FsmVariables.FindFsmInt("Bounce Min").Value;
            Write($"CORNER x={x:F2} axes={faces} state={fsm.ActiveStateName} remain={remaining} delta={Vector2.Distance(expected, pos):F5} predicted={expected-center} observed={pos-center}");
            Check(faces == Side.Corner && fsm.ActiveStateName == "DL" && remaining == 0 &&
                Vector2.Distance(expected, pos) < .06f, "Incorrect corner bounce");
            Destroy(obj);
            yield return null;
        }

        // Several projectiles active in the same frame, toggle and re-use.
        const int population = 6;
        var group = new GameObject[population];
        for (int i = 0; i < group.Length; ++i) group[i] = Spawn(-4.5f + 1.8f*i, -.8f);
        yield return null;
        foreach (var p in group) Fsm(p).SendEvent("UR");
        yield return null;
        Check(plugin.Live.Count == population && plugin.Drawing!.Visible, "Concurrent tracking");
        var drawing = plugin.Drawing ?? throw new InvalidOperationException("Missing renderer");
        for (int i = 0; i < population; i += 2) Fsm(group[i]).SendEvent("TINK LEFT");
        yield return null;
        for (int i = 0; i < population; ++i)
            Check(Track(group[i]).Returned == (i % 2 == 0), "Mixed projectile classification");
        void CheckStyle(Overlay batch, StrokeStyle style)
        {
            Check(batch.Visible && batch.Mesh.colors32[0].Equals((Color32)style.Tint), "Unexpected mesh tint or alpha");
            var v = batch.Mesh.vertices;
            Check(Mathf.Abs(Vector3.Distance(v[0], v[1]) - 2 * style.Width.Value) < .001f, "Unexpected mesh width");
        }
        CheckStyle(drawing, original);
        CheckStyle(overlay, returned);
        Write("CHECK mixed=3 original/3 returned, independent RGB/alpha/width, persistent after bounce");
        var gameCamera = GameCameras.SilentInstance.mainCamera;
        Write($"CAMERA-LIVE {drawing.Renderer.isVisible} layer={drawing.Renderer.gameObject.layer} cameraLayer={(gameCamera.cullingMask & (1 << drawing.Renderer.gameObject.layer)) != 0} cameraEnabled={gameCamera.enabled}");
        CheckProjection(drawing, gameCamera);
        int vertices = drawing.Mesh.vertexCount + overlay.Mesh.vertexCount;
        Check(vertices >= 4 * population, "Missing mesh legs");
        plugin.Settings.Enabled.Value = false;
        yield return null;
        Check(!drawing.Visible && !overlay.Visible, "Disabled overlay is visible");
        plugin.Settings.Enabled.Value = true;
        yield return null;
        Check(drawing.Visible && overlay.Visible && plugin.Live.Count == population, "Re-enable lost shots");
        Write($"CHECK simultaneous={plugin.Live.Count} vertices={vertices} toggle=off/on");
        Profile(plugin, GameCameras.SilentInstance.mainCamera);
        foreach (var p in group) p.SetActive(false);
        Check(plugin.Live.Count == 0 && !drawing.Visible && !overlay.Visible, "OnDisable did not clean up");
        returned.CopyFrom(original);
        yield return null;
        group[0].SetActive(true);
        yield return null;
        Fsm(group[0]).SendEvent("DL");
        yield return null;
        Check(plugin.Live.Count == 1 && Track(group[0]).Path.Count > 1 && !Track(group[0]).Returned &&
            drawing.Visible && !overlay.Visible, "Pooled reuse failed");
        Write($"CHECK reuse={Fsm(group[0]).ActiveStateName}");
        foreach (var p in group) Destroy(p);
        yield return null;
        var varied = VariedCases(root.transform, center, plugin);
        while (varied.MoveNext()) yield return varied.Current;
        foreach (Transform child in root.transform)
            if (child.gameObject.layer == 8) Destroy(child.gameObject);
        yield return null;

        // Sloped platforms. The response is a PlayMaker axis change, not a specular reflection.
        foreach (float angle in new[] { -15f, 15f, 30f, 55f, 70f })
        {
            var surface = Wall(root.transform, "Slope", new Vector2(0, -1.5f), new Vector2(25, 1), angle);
            obj = Spawn(-1, 2);
            yield return null;
            fsm = Fsm(obj);
            fsm.SendEvent("DR");
            yield return null;
            var route = Track(obj).Path;
            Vector2 expected = route.Points[1].Unity();
            var face = route.Turns[1];
            var slopeEnd = route.Points[route.Count - 1].Unity() - center;
            int initialCount = route.Count;
            for (int i = 0; i < 40 && fsm.ActiveStateName == "DR"; ++i) yield return clock;
            var pos = obj.GetComponent<Rigidbody2D>().position;
            Write($"SLOPE angle={angle} axes={face} state={fsm.ActiveStateName} delta={Vector2.Distance(expected, pos):F5} predicted={expected-center} observed={pos-center} initial={initialCount} end={slopeEnd}");
            Check(face == Side.FloorOrRoof && fsm.ActiveStateName == "UR" &&
                Vector2.Distance(expected, pos) < .06f, "Incorrect slope contact");
            if (angle > 45)
            {
                for (int i = 0; i < 8; i++)
                {
                    yield return clock;
                    var sample = obj.GetComponent<Rigidbody2D>();
                    Write($"SURFACE a={angle} k={i} state={fsm.ActiveStateName} pos={sample.position-center} v={sample.linearVelocity} next={(route.Points[1].Unity()-center)} count={route.Count} reason={route.Reason}");
                }
            }
            Destroy(obj); Destroy(surface);
            yield return null;
        }

        var special = RoomTests(root.transform, center, plugin);
        while (special.MoveNext()) yield return special.Current;
        var scene = SceneManager.CreateScene("CT-Test-Transient");
        SceneManager.MoveGameObjectToScene(root, scene);
        obj = Spawn(0, 0);
        yield return null;
        Fsm(obj).SendEvent("DL");
        yield return null;
        var unobstructed = Track(obj).Path;
        Write($"CHECK clip={unobstructed.Reason} end={unobstructed.Points[unobstructed.Count-1].Unity()-center}");
        Check(unobstructed.Reason == End.Camera, "Missing camera limit");
        yield return SceneManager.UnloadSceneAsync(scene);
        yield return null;
        Check(!drawing.Visible && !overlay.Visible && plugin.Live.Count == 0, "Scene unload left trajectories");
        Write("CHECK unloaded and empty");
        KeyboardCheck(plugin);
    }

    private void Profile(Plugin plugin, Camera camera)
    {
        var terrain = new Terrain();
        var drawing = plugin.Drawing!;
        void Frame(bool force)
        {
            drawing.Begin();
            foreach (var pair in plugin.Live)
            {
                var p = pair.Value;
                if (force) p.Dirty = true;
                p.Predict(terrain, plugin.Settings, camera);
                p.Draw(drawing);
            }
            drawing.Submit(camera);
        }
        foreach (bool force in new[] { false, true })
        {
            for (int i = 0; i < 10; ++i) Frame(force);
            const int n = 100;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            long startBytes = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < n; ++i) Frame(force);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - startBytes;
            watch.Stop();
            Write($"PERF count={plugin.Live.Count} frames={n} recast={force} cpu_ms={watch.Elapsed.TotalMilliseconds/n:F4} bytes_per_frame={(double)bytes/n:F1}");
        }
    }
}
