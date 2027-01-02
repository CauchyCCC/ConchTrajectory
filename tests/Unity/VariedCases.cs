using System;
using System.Collections;
using UnityEngine;
using ConchTrajectory.Core;

namespace ConchTrajectory.Lab;

public sealed partial class Lab
{
    private IEnumerator VariedCases(Transform parent, Vector2 center, Plugin plugin)
    {
        var clock = new WaitForFixedUpdate();
        var prefab = prefabs.Find(p => p.name == "Conch Projectile");
        var single = Instantiate(prefab, (Vector3)(center + new Vector2(-4,-2)), Quaternion.identity, parent);
        yield return null;
        var control = PlayMakerFSM.FindFsmOnGameObject(single, "Control");
        int id = single.GetComponent<ConchProjectileCollision>().GetInstanceID();
        control.SendEvent("UR");
        yield return null;
        var track = plugin.Live[id];
        Check(track.Path.Turns[1] == Side.FloorOrRoof, "Initial roof expected");
        var extra = Wall(parent, "CT inserted wall", new Vector2(1.25f,0), new Vector2(1,8));
        bool corrected = false;
        for(int k=0; k<11; ++k)
        {
            yield return clock;
            if (track.Path.Turns[1] == Side.Wall && track.Path.Points[1].X < center.x + .3f)
            {
                Write($"REFRESH altered terrain observed by tick {k+1}");
                corrected = true;
                break;
            }
        }
        Check(corrected, "Moved terrain was not picked up");
        Destroy(extra); Destroy(single);
        yield return null;

        single = Instantiate(prefab, (Vector3)center, Quaternion.identity, parent);
        yield return null;
        control = PlayMakerFSM.FindFsmOnGameObject(single, "Control");
        id = single.GetComponent<ConchProjectileCollision>().GetInstanceID();
        control.SendEvent("UR");
        foreach(var test in new[] { ("LEFT","UL"), ("DOWN","DL"), ("RIGHT","DR"), ("UP","UR") })
        {
            control.SendEvent("TINK " + test.Item1);
            yield return null;
            Check(plugin.Live[id].Returned && plugin.ReturnedDrawing!.Visible, "Deflection profile " + test.Item1);
            var path = plugin.Live[id].Path;
            var d = path.Points[1] - path.Points[0];
            Check(control.ActiveStateName == test.Item2 && (d.X > 0) == (test.Item2[1]=='R') &&
                (d.Y > 0) == (test.Item2[0]=='U'), "Bad parry " + test.Item1);
        }
        Write("PARRY all four TINK directions passed");
        Destroy(single);
        yield return null;

        const int n = 12;
        var shots = new GameObject[n];
        var handlers = new PlayMakerFSM[n];
        var bodies = new Rigidbody2D[n];
        var prior = new string[n];
        var routes = new Vector2[n][];
        var sides = new Side[n][];
        var passed = new int[n];
        var done = new bool[n];
        for (int i=0; i<n; ++i)
        {
            var pos = center + new Vector2(-4.9f + i%6*1.93f, i<6 ? -1.25f + .21f*i : .75f + .194f*(i-6));
            var obj = Instantiate(prefab, (Vector3)pos, Quaternion.identity, parent);
            shots[i] = obj;
            bodies[i] = obj.GetComponent<Rigidbody2D>();
            handlers[i] = PlayMakerFSM.FindFsmOnGameObject(obj, "Control");
        }
        yield return null;
        string[] dirs = { "UR", "DL", "DR", "UL" };
        for (int i = 0; i < n; i++)
        {
            prior[i] = dirs[i%4];
            handlers[i].SendEvent(prior[i]);
            var shot = plugin.Live[shots[i].GetComponent<ConchProjectileCollision>().GetInstanceID()];
            shot.Predict(new Terrain(), plugin.Settings, GameCameras.SilentInstance.mainCamera);
            var path = shot.Path;
            routes[i] = new Vector2[path.Count - 1];
            sides[i] = new Side[path.Count - 1];
            for(int k=1; k < path.Count; ++k)
            {
                routes[i][k-1] = path.Points[k].Unity();
                sides[i][k-1] = path.Turns[k];
            }
        }
        int compared = 0, accurate = 0;
        float max = 0;
        for(int tick=1; tick <= 145 && Array.IndexOf(done,false) >= 0; ++tick)
        {
            yield return clock;
            for (int i=0; i<n; ++i)
            {
                if (done[i]) continue;
                string state = handlers[i].ActiveStateName;
                if (state == prior[i]) continue;
                bool ended = state.StartsWith("Break") || state == "Recycle";
                int k = passed[i]++;
                if(k < routes[i].Length)
                {
                    float err = Vector2.Distance(routes[i][k],bodies[i].position);
                    var actual = ended ? Side.None :
                        (state[0]!=prior[i][0] ? Side.FloorOrRoof : 0) | (state[1]!=prior[i][1] ? Side.Wall : 0);
                    compared++;
                    max = Mathf.Max(max,err);
                    if (err < .08f && actual == sides[i][k]) accurate++;
                    else Write($"VARIANCE shot={i} turn={k} step={tick} {prior[i]}->{state} face={sides[i][k]}->{actual} delta={err:F4} aim={routes[i][k]-center} measured={bodies[i].position-center}");
                }
                else Write($"VARIANCE extra event shot={i} turn={k} state={state}");
                prior[i]=state;
                if(ended) done[i]=true;
            }
        }
        Write($"VOLLEY active={n} sameLayerIgnored={Physics2D.GetIgnoreLayerCollision(14,14)} compared={compared} accurate={accurate} peak={max:F5} completed={Array.TrueForAll(done,v=>v)}");
        Check(compared >= 48 && Array.TrueForAll(done,v=>v), "Incomplete concurrent launch");
        for (int i = 0; i < n; ++i)
            Check(routes[i].Length == passed[i], "Unexpected number of contacts on shot " + i);
        Check(accurate == compared, "Simultaneous volley trajectory mismatch");
        foreach(var p in shots) Destroy(p);
        yield return null;
        Check(plugin.Live.Count == 0 && !plugin.Drawing!.Visible, "Volley not cleared");
    }
}
