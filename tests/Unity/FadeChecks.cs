using System;
using System.Collections;
using ConchTrajectory.Core;
using UnityEngine;

namespace ConchTrajectory.Lab;

public sealed partial class Lab
{
    // Exercise the production mesh separately from the solver. The return leg
    // passes through the launch point, which must stay dim on the second pass.
    private void FadeMeshChecks(Plugin plugin, Camera camera)
    {
        var style = plugin.Settings.Original;
        var fade = style.FadeStrength ?? throw new InvalidOperationException("No enemy fade setting");
        var route = new Route();
        route.Reset(default);
        route.Append(new V(24, 0), Side.Wall);
        route.Append(new V(-16, 0), Side.None);
        using var overlay = new Overlay(style);
        Mesh Draw(Overlay batch, float head, bool twice = false)
        {
            batch.Begin();
            batch.Add(route, 0, Vector2.right * head);
            if (twice) batch.Add(route, 0, Vector2.right * head);
            batch.Submit(camera);
            return batch.Mesh;
        }

        var original = fade.Value;
        Color32 tint = style.Tint;
        try
        {
            var mesh = Draw(overlay, 0, true);
            var colours = mesh.colors32;
            var vertices = mesh.vertices;
            var uv = mesh.uv;
            // Five strips (including three gradient splits) and one marker per shot.
            Check(mesh.vertexCount == 48 && colours[0].Equals(tint) && colours[24].Equals(tint),
                "Distance must restart for each projectile");
            Check(colours[2].a == tint.a && Math.Abs(colours[6].a - .5f * tint.a) <= 1 &&
                Math.Abs(colours[18].a - .2f * tint.a) <= 1, "Near, middle and far vertex opacity");
            for (int i = 0; i < 20; ++i)
            {
                Check(colours[i].r == tint.r && colours[i].g == tint.g && colours[i].b == tint.b, "RGB drift");
                if (i > 0) Check(colours[i].a <= colours[i-1].a, "Return leg became brighter");
            }
            foreach (int k in new[] { 4, 8, 16 })
            {
                Check(vertices[k] == vertices[k - 1] && vertices[k + 1] == vertices[k - 2] &&
                    uv[k] == uv[k - 1] && uv[k + 1] == uv[k - 2] && colours[k].a == colours[k - 1].a,
                    "Dash phase, geometry or opacity discontinuity at a gradient split");
            }
            int dot = colours[20].a;
            var later = Draw(overlay, 10).colors32;
            Check(later[0].Equals(tint) && later[later.Length - 1].a > dot, "Marker did not brighten on approach");
            Check(route.Points[0].X == 0 && route.Count == 3, "Drawing altered the prediction");
            Write($"CHECK fade near={colours[0].a} middle={colours[6].a} far={colours[18].a} " +
                $"marker={dot}->{later[later.Length-1].a} second={colours[24].a} UV continuous");
            fade.Value = 1;
            Check(Draw(overlay, 0).colors32[18].a == 0, "Maximum fade");
            fade.Value = 0;
            var flat = Draw(overlay, 0).colors32;
            Check(flat.Length == 12 && flat[7].Equals(tint), "Zero fade must restore uniform lines");
            using var tool = new Overlay(plugin.Settings.Cutter);
            var aim = Draw(tool, 0).colors32;
            Check(aim.Length == 12 && aim[0].Equals(aim[7]), "Tool overlay must remain uniform");
        }
        finally { fade.Value = original; }
    }

    // Compare identical live shots at two strengths, then let the same shells
    // travel another half second. Capture only our dynamic mesh, never game art.
    private IEnumerator FadeScene(Transform root, Vector2 center, Plugin plugin)
    {
        var camera = GameCameras.SilentInstance.mainCamera;
        FadeMeshChecks(plugin, camera);
        var prefab = prefabs.Find(x => x.name == "Conch Projectile");
        var shots = new[]
        {
            Instantiate(prefab, (Vector3)(center + new Vector2(-4.2f, -1.5f)), Quaternion.identity, root),
            Instantiate(prefab, (Vector3)(center + new Vector2(3.7f, -1.9f)), Quaternion.identity, root),
            Instantiate(prefab, (Vector3)(center + new Vector2(.1f, 2.1f)), Quaternion.identity, root)
        };
        yield return null;
        string[] launches = { "UR", "UL", "DL" };
        for (int i = 0; i < shots.Length; ++i)
            PlayMakerFSM.FindFsmOnGameObject(shots[i], "Control").SendEvent(launches[i]);
        yield return new WaitForFixedUpdate();
        yield return null;
        var style = plugin.Settings.Original;
        var fade = style.FadeStrength!;
        float original = fade.Value;
        var batch = plugin.Drawing!;
        Check(plugin.Live.Count == 3 && batch.Visible, "Three live paths for visual comparison");
        int Render(float value, string file)
        {
            fade.Value = value;
            batch.Begin();
            foreach (var pair in plugin.Live) pair.Value.Draw(batch);
            batch.Submit(camera);
            return Capture(batch, center, file);
        }

        try
        {
            int before = Render(0, "fade-before.png");
            int after = Render(original, "fade-after.png");
            Check(after < before && after > 100, "Shader did not fade distant dashes");
            Write($"CHECK fade comparison three shots bright pixels={before}->{after}");
        }
        finally { fade.Value = original; }
        for (int i = 0; i < 25; ++i) yield return new WaitForFixedUpdate();
        yield return null;
        Check(plugin.Live.Count == 3 && batch.Visible, "Expected three moving paths");
        Capture(batch, center, "fade-later.png");
        foreach (var shot in shots) Destroy(shot);
        yield return null;
        Check(plugin.Live.Count == 0 && !batch.Visible, "Fade scene cleanup");
    }
}
