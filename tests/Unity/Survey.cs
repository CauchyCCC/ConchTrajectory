using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using ConchTrajectory.Core;

namespace ConchTrajectory.Lab;

public sealed partial class Lab
{
    // A population independent of the four hand-selected regression launches.
    // Log all disagreements, including predicted bounces which never happened.
    private sealed class Trial
    {
        internal GameObject Shot = null!;
        internal Rigidbody2D Body = null!;
        internal PlayMakerFSM Control = null!;
        internal Projectile Track = null!;
        internal string Launch = "", State = "";
        internal Vector2 Start, PreviousPosition;
        internal int Index, Minimum;
        internal bool Ended, Accurate = true;
        internal readonly Route Frozen = new();
        internal readonly Queue<string> Recent = new();
        internal string PriorTurns = "";
    }

    private static bool ContactAt(Route path, int index) =>
        index < path.Count && (path.Turns[index] != Side.None || index == path.Count-1 && path.Reason == End.Break);

    private static void Snapshot(Trial a, Route path)
    {
        // A path can bend while leaving a ledge, with no impact event.
        Check(path.Count >= 2, "No initial path at " + a.Start);
        a.Frozen.Reset(path.Points[0]);
        a.Frozen.Reason = path.Reason;
        for (int k = 1; k < path.Count; ++k)
            if (path.Turns[k] != Side.None || k == path.Count-1)
                a.Frozen.Append(path.Points[k], path.Turns[k]);
    }

    private IEnumerator Survey(ToolItem? cutter = null, Transform? rig = null)
    {
        var plugin = Plugin.Instance ?? throw new Exception("Missing production plugin");
        var cam = GameCameras.SilentInstance.mainCamera;
        Vector2 center = cam.transform.position;
        var clock = new WaitForFixedUpdate();
        Check(SceneManager.GetActiveScene().name.Contains("Menu"), "Survey requires the title scene");
        Check(Physics2D.GetIgnoreLayerCollision(14,14), "Concurrent samples require ignored projectile contacts");
        int seed = 143620;
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-ct-seed");
        if (index >= 0) seed = int.Parse(args[index+1]);
        var random = new System.Random(seed);
        var terrain = new Terrain();
        bool aiming = cutter != null;
        int sites = aiming ? 1 : 12;
        var rooms = ReadRooms();
        Check(rooms.Count == 4, "Room data missing");
        int attempts = 0, scored = 0, closeHits = 0, same = 0, observed = 0, extra = 0;
        foreach (var map in rooms)
        // The tool's damage trigger can deflect other tools. Test one at a
        // time to isolate terrain from additional parries and damage events.
        for (int pass = 0; pass < (aiming ? 12 : 1); ++pass)
        {
            string[] directions = aiming ? new[] { pass % 2 == 0 ? "DL" : "DR" } : new[] { "UR","UL","DL","DR" };
            var root = new GameObject("CT survey " + map.Key);
            root.transform.position = center;
            foreach (var row in map.Value) AddSurface(root.transform, row);
            yield return clock;
            bool heavy = map.Key == "coral_23" || map.Key == "coral_27";
            string preset = map.Key == "coral_11" ? "EXTEND BOUNCES" :
                map.Key == "coral_27" ? "EXTEND BOUNCES SLIGHTLY" : "";
            var prefab = aiming ? cutter!.Usage.ThrowPrefab :
                prefabs.Find(x => x.name == (heavy ? "Conch Projectile Heavy" : "Conch Projectile"));
            var trials = new List<Trial>();
            for (int i=0; i<sites; ++i)
            {
                Vector2 origin = default;
                for (int retry=0; ; ++retry)
                {
                    Check(retry < 200, "No free survey site");
                    origin = new Vector2((float)random.NextDouble() * 24 - 12, (float)random.NextDouble() * 13 - 6.5f);
                    var free = aiming ? new Vector2(5, 2.2f) : new Vector2(1.7f,1.7f);
                    if (!Physics2D.OverlapBox(center + origin, free, 0, (1<<8)|(1<<15))) break;
                }
                foreach (string direction in directions)
                {
                    var trial = new Trial { Launch = direction, State = direction, Start = origin };
                    int sign = direction == "DR" ? 1 : -1;
                    if (aiming)
                    {
                        rig!.position = (Vector3)(center + origin - new Vector2(sign * 1.1f, .35f));
                        rig.localScale = new Vector3(-sign, 1, 1);
                        Check(plugin.Aim.PredictFrom(cutter!, rig, sign > 0, false, cam, plugin.Settings), "Aim survey");
                        Snapshot(trial, plugin.Aim.Path);
                        for (int k = 1; k < plugin.Aim.Path.Count; ++k)
                        {
                            var leg = plugin.Aim.Path.Points[k].Unity() - center;
                            trial.PriorTurns += $" {plugin.Aim.Path.Turns[k]}={leg.ToString("F5")}";
                        }
                        Check(Vector2.Distance(trial.Frozen.Points[0].Unity(), center + origin) < .001f, "Survey origin");
                    }
                    var shot = Instantiate(prefab, (Vector3)(center + origin), Quaternion.identity, root.transform);
                    if (aiming) shot.transform.localScale = new Vector3(sign, 1, 1);
                    trial.Shot = shot;
                    trial.Body = shot.GetComponent<Rigidbody2D>();
                    trial.Control = PlayMakerFSM.FindFsmOnGameObject(shot, "Control");
                    trials.Add(trial);
                }
            }
            if (aiming)
            {
                // The tool starts automatically. Do not force the state or the velocity.
                for (int frame = 0; frame < 60 && plugin.Live.Count != trials.Count; ++frame) yield return null;
                Check(plugin.Live.Count == trials.Count, "Missing tool launches");
            }
            else
            {
                // Keep the cost of instantiating the population out of the launch frame.
                yield return null;
                yield return null;
                yield return null;
            }
            Write($"TIMING {map.Key} dt={Time.deltaTime:F6} smooth={Time.smoothDeltaTime:F6} phase={Time.timeAsDouble-Time.fixedTimeAsDouble:F6}");
            foreach (var a in trials)
            {
                if (!aiming)
                {
                    if (preset.Length != 0) a.Control.SendEvent(preset);
                    a.Control.SendEvent(a.Launch);
                }
                else Check(a.Control.ActiveStateName == a.Launch, "Unexpected tool launch state");
                a.PreviousPosition = a.Body.position;
                a.Minimum = a.Control.FsmVariables.FindFsmInt("Bounce Min").Value;
                a.Track = plugin.Live[a.Shot.GetComponent<ConchProjectileCollision>().GetInstanceID()];
                a.Track.Predict(terrain, plugin.Settings, cam);
                if (!aiming) Snapshot(a, a.Track.Path);
            }
            int count = 0, local = 0, remote = 0, finished = 0, clean = 0, over = 0;
            for (int tick = 1; tick <= 155 && finished < trials.Count; ++tick)
            {
                yield return clock;
                foreach (var a in trials)
                {
                    if (a.Ended) continue;
                    string state = a.Control.ActiveStateName;
                    int min = a.Control.FsmVariables.FindFsmInt("Bounce Min").Value;
                    var previous = a.PreviousPosition;
                    a.PreviousPosition = a.Body.position;
                    var live = a.Track.Path;
                    var to = live.Count >= 2 ? live.Points[1].Unity() - center : Vector2.zero;
                    var cast = Physics2D.BoxCast(a.Body.position, a.Shot.GetComponent<BoxCollider2D>().bounds.size, 0, a.Body.linearVelocity.normalized, 3, 256);
                    var life = a.Control.FsmVariables.FindFsmFloat("Life Timer").Value;
                    a.Recent.Enqueue($"  tick={tick} now={state} pos={(a.Body.position-center).ToString("F5")} v={a.Body.linearVelocity} min={min} life={life:F5} next={to.ToString("F5")} dest={cast.collider?.name} hit={cast.distance:F5} n={cast.normal.ToString("F3")} camera={((Vector2)cam.transform.position-center).ToString("F5")}");
                    if (a.Recent.Count > 4) a.Recent.Dequeue();
                    if (state == a.State && min == a.Minimum) continue;
                    bool fly = state == "UR" || state == "UL" || state == "DR" || state == "DL";
                    bool contact = fly || min < a.Minimum;
                    var pos = a.Body.position;
                    int j = a.Index + 1;
                    string reference = $"{map.Key} {a.Start.ToString("F5")} {a.Launch} t={tick} j={j} {a.State}->{state} at={(pos-center).ToString("F4")}";
                    if (contact)
                    {
                        bool traced = false;
                        void Trace()
                        {
                            if (traced) return;
                            traced = true;
                            Write($"  history {a.PriorTurns}");
                            foreach (string frame in a.Recent) Write(frame);
                            var dir = new Vector2(a.State[1] == 'R' ? 1 : -1, a.State[0] == 'U' ? 1 : -1);
                            var half = (Vector2)a.Shot.GetComponent<BoxCollider2D>().bounds.extents;
                            var actualContacts = new ContactPoint2D[10];
                            int n = a.Body.GetContacts(actualContacts);
                            for (int i=0; i<n; ++i)
                            {
                                var c = actualContacts[i];
                                Write($"  contact {c.collider.name} point={(c.point-center).ToString("F5")} n={c.normal.ToString("F5")} separation={c.separation:F6}");
                            }
                            foreach (var h in Physics2D.BoxCastAll(previous, half*2, 0, dir, 1, 256))
                                Write($"  cast {h.collider.name} dist={h.distance:F5} p={(h.point-center).ToString("F5")} n={h.normal.ToString("F5")}");
                            Write($"  route end={a.Frozen.Reason} {(a.Frozen.Points[a.Frozen.Count-1].Unity()-center).ToString("F5")}");
                            for(int i = -1; i<=1; i++)
                            {
                                var v = pos + new Vector2(half.x * i, half.y * dir.y);
                                var h = pos + new Vector2(half.x * dir.x, half.y * i);
                                var y = Physics2D.Raycast(v, Vector2.up * dir.y, .15f, 256);
                                var x = Physics2D.Raycast(h, Vector2.right * dir.x, .15f, 256);
                                if (y) Write($"  vertical {i} {y.collider.name} dist={y.distance:F5} n={y.normal.ToString("F5")}");
                                if (x) Write($"  horizontal {i} {x.collider.name} dist={x.distance:F5} n={x.normal.ToString("F5")}");
                            }
                        }
                        Side actual = !fly ? Side.None :
                            (state[0] != a.State[0] ? Side.FloorOrRoof : 0) | (state[1] != a.State[1] ? Side.Wall : 0);
                        bool Match(Route r, int k, string title)
                        {
                            if (!ContactAt(r,k))
                            {
                                Write($"MISS {title} {reference} no contact predicted, end={r.Reason} count={r.Count}");
                                Trace();
                                return false;
                            }
                            var expected = r.Points[k].Unity();
                            var err = Vector2.Distance(expected,pos);
                            if (r.Turns[k] == actual && err <= .10f) return true;
                            Write($"MISS {title} {reference} pred={(expected-center).ToString("F4")} axes={r.Turns[k]}->{actual} error={err:F5} end={r.Reason}");
                            Trace();
                            return false;
                        }
                        if (Match(a.Frozen,j,"frozen")) ++remote; else a.Accurate = false;
                        int next = 1;
                        while (next < live.Count-1 && live.Turns[next] == Side.None) ++next;
                        if (Match(live,next,"live")) ++local;
                        var atLaunch = j < a.Frozen.Count ? (a.Frozen.Points[j].Unity()-center).ToString("F5") : "missing";
                        a.PriorTurns += $" {tick} {state} {(pos-center).ToString("F5")}~{atLaunch}";
                        ++count;
                        ++a.Index;
                    }
                    if (!fly)
                    {
                        if (ContactAt(a.Frozen, a.Index+1))
                        {
                            Write($"EXCESS {reference} still predicted {a.Frozen.Count-a.Index-1} point(s)");
                            a.Accurate = false;
                            ++over;
                        }
                        a.Ended = true;
                        ++finished;
                        if (a.Accurate) ++clean;
                    }
                    else
                    {
                        a.Track.Predict(terrain,plugin.Settings,cam);
                        a.State = state;
                        a.Minimum = min;
                    }
                }
            }
            Write($"SURVEY {map.Key} finished={finished}/{trials.Count} exact={clean} contacts={count} frozen={remote} live={local} excess={over}");
            Check(finished == trials.Count, "Unfinished samples");
            attempts += finished; scored += clean; closeHits += local; same += remote; observed += count; extra += over;
            Destroy(root);
            yield return null;
            Check(plugin.Live.Count == 0 && plugin.Drawing?.Visible != true && plugin.ToolDrawing?.Visible != true &&
                plugin.ReturnedDrawing?.Visible != true, "Stale survey objects");
        }
        string group = aiming ? "AIM rooms" : "SURVEY total";
        Write($"{group} seed={seed} shots={attempts} exact={scored} contacts={observed} frozen={same} live={closeHits} excess={extra}");
        Check(observed > (aiming ? 40 : 80), "Insufficient contacts");
        Check(closeHits >= .95f * observed && same >= .90f * observed, "Contact accuracy regression");
    }
}
