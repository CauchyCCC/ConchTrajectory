using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using UnityEngine;
using ConchTrajectory.Core;

namespace ConchTrajectory.Lab;

public sealed partial class Lab
{
    private static GameObject CeilingTrigger(Transform parent, Vector2 pos, Vector2 size)
    {
        var go = Wall(parent, "CT trigger", pos, size);
        go.layer = 15;
        var col = go.GetComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.includeLayers = 1 << 14;
        go.AddComponent<SendEnemyMessageTrigger>().eventName = "ROOF";
        return go;
    }

    private static void AddSurface(Transform root, string[] row)
    {
        float F(int n) => float.Parse(row[n], CultureInfo.InvariantCulture);
        Vector2 Pair(int n) => new Vector2(F(n), F(n+1));
        if (row[0] == "BOX" || row[0] == "ROOF")
        {
            var go = row[0] == "ROOF" ? CeilingTrigger(root, Pair(1), Pair(3)) : Wall(root, "box", Pair(1), Pair(3), F(5));
            go.GetComponent<BoxCollider2D>().edgeRadius = F(6);
            return;
        }
        var host = new GameObject("CT " + row[0]) { layer = 8 };
        host.transform.SetParent(root, false);
        var vertices = new Vector2[(row.Length - 1) / 2];
        for (int n = 0; n < vertices.Length; n++) vertices[n] = Pair(1 + n * 2);
        if (row[0] == "EDGE") host.AddComponent<EdgeCollider2D>().points = vertices;
        else if (row[0] == "POLY") host.AddComponent<PolygonCollider2D>().points = vertices;
        else throw new InvalidOperationException("Unexpected test shape");
    }

    private IEnumerator RoomTests(Transform root, Vector2 center, Plugin plugin)
    {
        var now = new WaitForFixedUpdate();
        var normal = prefabs.Find(x => x.name == "Conch Projectile");
        var heavy = prefabs.Find(x => x.name == "Conch Projectile Heavy");
        var trigger = CeilingTrigger(root, new Vector2(0, 4), new Vector2(16, 1));
        var shot = Instantiate(normal, (Vector3)center, Quaternion.identity, root);
        yield return null;
        var fsm = PlayMakerFSM.FindFsmOnGameObject(shot, "Control");
        fsm.SendEvent("UR");
        yield return null;
        int sid = shot.GetComponent<ConchProjectileCollision>().GetInstanceID();
        var forecast = plugin.Live[sid].Path;
        var point = forecast.Points[1].Unity();
        Write($"TRIGGER predicted={point-center} turn={forecast.Turns[1]} layersIgnored={Physics2D.GetIgnoreLayerCollision(14,15)}");
        for (int i = 0; i < 18 && fsm.ActiveStateName == "UR"; ++i)
        {
            yield return now;
            var pos = shot.GetComponent<Rigidbody2D>().position;
            Write($"TRIGGER step={i} state={fsm.ActiveStateName} pos={pos-center} delta={Vector2.Distance(pos,point):F4}");
        }
        Write($"TRIGGER result={fsm.ActiveStateName} distance={Vector2.Distance(shot.GetComponent<Rigidbody2D>().position, point):F5}");
        Check(fsm.ActiveStateName == "DR" && Vector2.Distance(shot.GetComponent<Rigidbody2D>().position, point) < .04f, "ROOF trigger");
        Destroy(shot); Destroy(trigger);
        yield return null;
        var calibration = StepBoundary(root, center, plugin, normal);
        while (calibration.MoveNext()) yield return calibration.Current;

        var data = ReadRooms();
        Check(data.Count == 4, "Expected four local fixtures");
        foreach (var map in data)
        {
            var terrainRoot = new GameObject("CT " + map.Key);
            terrainRoot.transform.SetParent(root, false);
            foreach (var row in map.Value) AddSurface(terrainRoot.transform, row);
            yield return now;
            bool isHeavy = map.Key == "coral_23" || map.Key == "coral_27";
            string preset = map.Key == "coral_11" ? "EXTEND BOUNCES" :
                map.Key == "coral_27" ? "EXTEND BOUNCES SLIGHTLY" : "";
            Vector2 origin = map.Key == "coral_03" ? new Vector2(0, -2) :
                map.Key == "coral_23" ? new Vector2(-5.5f, -2.8f) : Vector2.zero;
            // Choose only unobstructed origins in the selected local geometry.
            if (Physics2D.OverlapBox(center+origin, new Vector2(1.3f,1.3f), 0, 1<<8))
            {
                for(int k = 1; k < 12; ++k)
                    if (!Physics2D.OverlapBox(center+Vector2.down*k, new Vector2(1.3f,1.3f), 0, 1<<8))
                    { origin = Vector2.down*k; break; }
            }
            int hits=0, same=0;
            float worst = 0;
            foreach (var direction in new[] { "UR", "UL", "DL", "DR" })
            {
                shot = Instantiate(isHeavy ? heavy : normal, (Vector3)(center+origin), Quaternion.identity, root);
                yield return null;
                fsm = PlayMakerFSM.FindFsmOnGameObject(shot, "Control");
                if (preset.Length != 0) fsm.SendEvent(preset);
                fsm.SendEvent(direction);
                sid = shot.GetComponent<ConchProjectileCollision>().GetInstanceID();
                var body = shot.GetComponent<Rigidbody2D>();
                string saved = direction;
                bool valid = false;
                Vector2 expected = default;
                Side side = default;
                End reason = default;
                int points = 0;
                var frozen = new List<Vector2>();
                var frozenSides = new List<Side>();
                int seen = 0;
                float firstPeak = 0;
                bool diverged = false;
                for (int k = 0; k < 155 && shot && shot.activeInHierarchy; k++)
                {
                    var state = fsm.ActiveStateName;
                    if (state != saved)
                    {
                        bool fly = state == "UR" || state == "UL" || state == "DR" || state == "DL";
                        Side observedSide = !fly ? Side.None : (state[0] != saved[0] ? Side.FloorOrRoof : 0) |
                            (state[1] != saved[1] ? Side.Wall : 0);
                        if (fly || seen < frozenSides.Count && frozenSides[seen] != Side.None)
                        {
                            float atStart = seen < frozen.Count ? Vector2.Distance(frozen[seen], body.position) : -1;
                            var predictedSide = seen < frozen.Count ? frozenSides[seen] : Side.None;
                            if (atStart < 0 || atStart > .1f || predictedSide != observedSide)
                            {
                                Write($"REMOTE {map.Key} {direction} index={seen} axes={predictedSide}->{observedSide} error={atStart:F4} pos={body.position-center}");
                                diverged = true;
                            }
                            firstPeak = Mathf.Max(firstPeak, atStart);
                            seen++;
                        }
                        if (valid && (fly || reason == End.Break && points == 2))
                        {
                            float err = Vector2.Distance(expected, body.position);
                            Side face = observedSide;
                            bool matches = face == side && err <= .10f;
                            hits++;
                            if (matches) same++;
                            worst = Mathf.Max(worst, err);
                            Write($"TERRAIN {map.Key} launch={direction} k={k} state={saved}->{state} axes={side} result={face} error={err:F5} estimated={expected-center} observed={body.position-center} ok={matches}");
                        }
                        if (!fly) break;
                        saved=state;
                        valid=false;
                    }
                    if (!valid && plugin.Live.TryGetValue(sid, out var t) && !t.Dirty && t.Path.Count > 1)
                    {
                        var path = t.Path;
                        side = path.Turns[1];
                        points = path.Count;
                        expected = path.Points[1].Unity();
                        reason = path.Reason;
                        if (frozen.Count == 0)
                        {
                            for (int i = 1; i < points; ++i)
                            {
                                frozen.Add(path.Points[i].Unity()); frozenSides.Add(path.Turns[i]);
                            }
                        }
                        valid = true;
                    }
                    yield return now;
                }
                Write($"FROZEN {map.Key} {direction} count={seen} peak={firstPeak:F5} diverged={diverged}");
                Check(!diverged, "Initial bounce path diverged in " + map.Key + " " + direction);
                Destroy(shot);
                yield return null;
            }
            Write($"ROOM-RESULT {map.Key} shapes={map.Value.Count} start={origin} matches={same}/{hits} peak={worst:F5}");
            Check(hits > 0 && same == hits, "Unexpected terrain contact error in " + map.Key);
            Destroy(terrainRoot);
            yield return null;
        }
    }

    private static Dictionary<string, List<string[]>> ReadRooms()
    {
        var data = new Dictionary<string, List<string[]>>();
        string room = "";
        foreach (string line in File.ReadLines(Path.Combine(Paths.BepInExRootPath, "rooms.tsv")))
        {
            string[] row = line.Split('\t');
            if (row[0] == "ROOM") { room = row[1]; data.Add(room, new List<string[]>()); }
            else data[room].Add(row);
        }
        return data;
    }

    private IEnumerator StepBoundary(Transform root, Vector2 center, Plugin plugin, GameObject prefab)
    {
        var now = new WaitForFixedUpdate();
        var roof = Wall(root, "Tick boundary roof", new Vector2(0, 4), new Vector2(40, 1));
        var delta = new[] { -.003f, -.002f, -.0019f, -.0018f, -.0017f, -.0016f, -.0015f, -.0014f, -.0013f, -.00126f, -.00125f, -.0012f, -.001f, -.0005f, 0, .0005f };
        var objects = new GameObject[delta.Length];
        var controls = new PlayMakerFSM[delta.Length];
        var bodies = new Rigidbody2D[delta.Length];
        var origins = new Vector2[delta.Length];
        var done = new bool[delta.Length];
        var predictions = new Vector2[delta.Length];
        const int steps = 6;
        float component = 25 * Time.fixedDeltaTime * Mathf.Sqrt(.5f);
        for (int i=0; i<delta.Length; ++i)
        {
            var pos = center + new Vector2(-13+i*1.55f, 2.995f - steps*component - delta[i]);
            objects[i] = Instantiate(prefab, (Vector3)pos, Quaternion.identity, root);
            controls[i] = PlayMakerFSM.FindFsmOnGameObject(objects[i], "Control");
            bodies[i] = objects[i].GetComponent<Rigidbody2D>();
        }
        yield return null;
        for(int i=0; i<delta.Length; ++i)
        {
            origins[i] = bodies[i].position;
            controls[i].SendEvent("UR");
            var tracked = plugin.Live[objects[i].GetComponent<ConchProjectileCollision>().GetInstanceID()];
            tracked.Predict(new Terrain(), plugin.Settings, GameCameras.SilentInstance.mainCamera);
            predictions[i] = tracked.Path.Points[1].Unity();
        }
        for(int k=0; k<steps+3; ++k)
        {
            yield return now;
            for(int i=0; i<delta.Length; ++i)
            {
                if(done[i] || controls[i].ActiveStateName == "UR") continue;
                done[i] = true;
                Check(Vector2.Distance(predictions[i], bodies[i].position) < .03f, "Wrong CCD tick at " + delta[i]);
                Write($"BOUNDARY offset={delta[i]:F6} tick={(bodies[i].position.x - origins[i].x)/component:F3} y={(bodies[i].position.y-center.y):F5} error={Vector2.Distance(predictions[i],bodies[i].position):F5}");
            }
        }
        Check(Array.TrueForAll(done, value => value), "Incomplete boundary sweep");
        foreach(var obj in objects) Destroy(obj);
        Destroy(roof);
        yield return null;
    }
}
