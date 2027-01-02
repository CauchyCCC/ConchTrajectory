using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace ConchTrajectory.Lab;

public sealed partial class Lab
{
    private IEnumerator AimCheck()
    {
        yield return new WaitForSecondsRealtime(.5f);
        var tool = ToolItemManager.GetToolByName("Conch Drill");
        var prefab = tool.Usage.ThrowPrefab;
        var plugin = Plugin.Instance ?? throw new InvalidOperationException("Mod not loaded");
        var settings = plugin.Settings;
        Check(!settings.AimEnabled.Value, "Aim must start off");
        settings.AimEnabled.Value = true;
        settings.Enabled.Value = false;
        var fsm = prefab.GetComponents<PlayMakerFSM>()[0];
        var usage = tool.Usage;
        var waterTag = fsm.FsmVariables.FindFsmString("Water Tag")?.Value;
        Write($"TOOL {tool.DisplayName} prefab={prefab.name} speed={fsm.FsmVariables.FindFsmFloat("Speed")?.Value} " +
            $"scale={prefab.transform.localScale} toHero={usage.ScaleToHero} flip={usage.FlipScale} alt={usage.UseAltForQuickSling} " +
            $"offset={usage.ThrowOffset} range={GlobalSettings.Gameplay.ToolCameraDistanceBreak} water={waterTag}");
        var rig = new GameObject("CT throw anchors").transform;
        LoadAnchors(rig);
        var view = GameCameras.SilentInstance.mainCamera;
        Vector2 center = view.transform.position;
        var root = new GameObject("CT lab tool arena");
        root.transform.position = center;
        Wall(root.transform, "Floor", new Vector2(0, -4), new Vector2(16, 1));
        Wall(root.transform, "Roof", new Vector2(0, 4), new Vector2(16, 1));
        Wall(root.transform, "Left", new Vector2(-7, 0), new Vector2(1, 10));
        Wall(root.transform, "Right", new Vector2(7, 0), new Vector2(1, 10));
        var clock = new WaitForFixedUpdate();
        yield return clock;
        var aim = plugin.Aim;
        Check(!aim.Predict(view, settings), "No aim on title screen");
        var terrain = new Terrain();
        int centred = 0, live = 0, total = 0, samples = 0;
        float peak = 0, peakLive = 0;
        foreach (var (facing, sliding, jitter) in new[] {
            (true, false, 0f), (false, false, 0f), (true, true, 0f), (false, true, 0f),
            (true, false, -.1f), (false, false, .1f), (true, true, .1f), (false, true, -.1f) })
        {
            int sign = facing != sliding ? 1 : -1;
            rig.localScale = new Vector3(facing ? -1 : 1, 1, 1);
            rig.position = (Vector3)(center + new Vector2(-sign * 2.1f, .35f));
            var before = UnityEngine.Random.state;
            Check(aim.PredictFrom(tool, rig, facing, sliding, view, settings), "Prelaunch path");
            Check(UnityEngine.Random.state.Equals(before) && plugin.Live.Count == 0, "Preview changed game state");
            Vector2 pos = center + new Vector2(-sign, .7f);
            var path = aim.Path;
            var predicted = new Vector2[path.Count];
            for (int n = 0; n < path.Count; n++) predicted[n] = path.Points[n].Unity();
            Check(Vector2.Distance(predicted[0], pos) < .0001f && path.Count > 3, "Origin using native anchors");
            Check(Mathf.Sign(predicted[1].x - pos.x) == sign && predicted[1].y < pos.y, "Prelaunch direction");
            Write($"PREVIEW right={facing} wall={sliding} jitter={jitter:F2} count={path.Count} reason={path.Reason} " +
                string.Join(" ", Array.ConvertAll(predicted, v => (v - center).ToString("F4"))));
            if (samples++ == 0)
            {
                using var overlay = new Overlay(settings.Cutter);
                overlay.Begin();
                aim.Draw(overlay);
                overlay.Submit(view);
                Check(overlay.Visible && overlay.Mesh.colors32[0].Equals((Color32)settings.Cutter.Tint), "Aim mesh");
                Capture(overlay, center, "aim.png");
            }
            var shot = Instantiate(prefab, (Vector3)(pos + jitter * Vector2.up), Quaternion.identity, root.transform);
            if (usage.ScaleToHero)
            {
                var scale = prefab.transform.localScale;
                scale.x *= usage.FlipScale ? sign : -sign;
                shot.transform.localScale = scale;
            }
            var control = PlayMakerFSM.FindFsmOnGameObject(shot, "Control");
            var body = shot.GetComponent<Rigidbody2D>();
            int id = shot.GetComponent<ConchProjectileCollision>().GetInstanceID();
            string old = "";
            int actual = 0;
            bool sawLive = false;
            Vector2 next = default;
            for (int i = 0; i < 220 && shot && shot.activeInHierarchy; i++)
            {
                var state = control.ActiveStateName;
                if (state is "DR" or "DL" or "UR" or "UL" or "Break")
                {
                    if (state != old)
                    {
                        if (old != "")
                        {
                            ++actual; ++total;
                            float liveError = Vector2.Distance(next, body.position);
                            float previewError = actual < predicted.Length ? Vector2.Distance(predicted[actual], body.position) : 100;
                            Write($"SHOT {sign} {i} {state} {body.position-center:F5} live={liveError:F5} pre={previewError:F5}");
                            if (jitter == 0)
                            {
                                peak = Mathf.Max(peak, previewError);
                                Check(previewError < .10f, "Centred preview mismatch");
                                ++centred;
                            }
                            peakLive = Mathf.Max(peakLive, liveError);
                            Check(liveError < .10f, "Live path failed to correct for spawn offset");
                            ++live;
                        }
                        else
                        {
                            Check(state == (sign > 0 ? "DR" : "DL"), "Native throw heading");
                            Check(Mathf.Abs(body.linearVelocity.x - sign * 33.8074f) < .01f, "Initial velocity");
                        }
                        old = state;
                        if (state == "Break") break;
                        var track = plugin.Live[id];
                        Check(track.IsCutter && !track.Returned, "Tool classification");
                        track.Predict(terrain, settings, view);
                        Check(track.Path.Count > 1, "Empty live path");
                        next = track.Path.Points[1].Unity();
                    }
                    if (plugin.ToolDrawing?.Visible == true) sawLive = true;
                }
                yield return clock;
            }
            Check(actual >= 4 && old == "Break" && sawLive, "Missing tool flight, rendering or break");
            if (jitter == 0) Check(actual == predicted.Length - 1, "Unexpected preview length");
            if (shot) Destroy(shot);
            yield return null;
            yield return null;
            Check(plugin.Live.Count == 0 && plugin.ToolDrawing?.Visible != true, "Stale tool path");
        }
        Write($"AIM shots={samples} centred={centred} peak={peak:F5} live={live}/{total} livePeak={peakLive:F5}");

        // Match the close-anchor ray in HeroController.ThrowTool on both sides.
        rig.localScale = Vector3.one;
        foreach (bool slide in new[] { false, true })
        {
            float x = slide ? 5.75f : -5.75f;
            rig.position = (Vector3)(center + new Vector2(x, .35f));
            Check(aim.PredictFrom(tool, rig, false, slide, view, settings), "Close-wall preview");
            Check(Vector2.Distance(aim.Path.Points[0].Unity(), center + new Vector2(x, .7f)) < .001f, "Close anchor");
        }
        Write("AIM close anchor and wall-slide direction passed");

        foreach (bool horizontal in new[] { true, false })
        foreach (int sign in new[] { -1, 1 })
        {
            rig.localScale = new Vector3(-sign, 1, 1);
            rig.position = (Vector3)(center + new Vector2(-2.1f * sign, .35f));
            var surface = Wall(root.transform, "CT water",
                horizontal ? new Vector2(0, -1.2f) : new Vector2(2 * sign, -.1f),
                horizontal ? new Vector2(14, .1f) : new Vector2(.1f, 4));
            surface.layer = 25;
            surface.tag = waterTag;
            surface.GetComponent<BoxCollider2D>().isTrigger = true;
            yield return clock;
            aim.Invalidate();
            Check(aim.PredictFrom(tool, rig, sign > 0, false, view, settings), "Water preview");
            Check(aim.Path.Count == 2 && aim.Path.Turns[1] == Core.Side.None &&
                aim.Path.Reason == Core.End.Break, "Water must terminate path");
            var expected = aim.Path.Points[1].Unity();
            var shot = Instantiate(prefab, (Vector3)(center + new Vector2(-sign, .7f)), Quaternion.identity, root.transform);
            shot.transform.localScale = new Vector3(sign, 1, 1);
            var control = PlayMakerFSM.FindFsmOnGameObject(shot, "Control");
            var body = shot.GetComponent<Rigidbody2D>();
            for (int i = 0; i < 48 && shot && shot.activeInHierarchy; ++i)
            {
                if (control.ActiveStateName is "Break" or "Splash") break;
                yield return clock;
            }
            float error = Vector2.Distance(expected, body.position);
            Write($"AIM water horizontal={horizontal} sign={sign} expected={expected - center:F4} " +
                $"actual={control.ActiveStateName} pos={body.position - center:F4} delta={error:F5}");
            Check(error < .1f && control.ActiveStateName == "Splash", "Water break point");
            Destroy(shot);
            Destroy(surface);
            yield return null;
        }
        Destroy(root);
        yield return null;
        yield return clock;
        var survey = Survey(tool, rig);
        while (survey.MoveNext()) yield return survey.Current;
        settings.AimEnabled.Value = false;
        Check(aim.Path.Count == 0 && plugin.ToolDrawing?.Visible != true, "Disabling aim");
        aim.Reset();
        Destroy(rig.gameObject);
    }

    private void LoadAnchors(Transform rig)
    {
        var file = Path.Combine(Application.streamingAssetsPath, "aa/StandaloneWindows64/heroloading_assets_all.bundle");
        string name = System.Text.RegularExpressions.Regex.Match(
            System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(file)), @"[a-f0-9]{32}\.bundle").Value;
        AssetBundle? bundle = null;
        foreach (var b in AssetBundle.GetAllLoadedAssetBundles())
            if (b.name == name || b.name == Path.GetFileName(file)) bundle = b;
        if (!bundle) bundle = AssetBundle.LoadFromFile(file);
        if (!bundle) throw new InvalidOperationException("Hero bundle unavailable");
        var go = bundle!.LoadAsset<GameObject>("Assets/Prefabs/Heroes/Hero_Hornet.prefab");
        var hero = go.GetComponentInChildren<HeroController>(true);
        foreach (string key in new[] { "toolThrowPoint", "toolThrowClosePoint", "toolThrowWallPoint" })
        {
            var p = (Transform)typeof(HeroController).GetField(key, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(hero);
            Check(p.parent == hero.transform, "Throw anchor hierarchy");
            var anchor = new GameObject(p.name).transform;
            anchor.SetParent(rig, false);
            anchor.localPosition = p.localPosition;
            anchor.localRotation = p.localRotation;
            anchor.localScale = p.localScale;
            Write($"THROW {key} '{p.name}' pos={p.localPosition:F4}");
        }
    }
}
