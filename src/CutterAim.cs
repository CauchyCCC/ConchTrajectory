using System.Reflection;
using ConchTrajectory.Core;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ConchTrajectory;

// Pre-throw queries are made against the real physics scene, using only the
// inactive prefab's geometry. No player action, RNG sample or dummy shot.
internal sealed class CutterAim
{
    internal const string ItemName = "Conch Drill";
    private readonly Terrain terrain = new();
    private readonly RaycastHit2D[] closeHits = new RaycastHit2D[1];
    private ToolItem? tool;
    private BoxCollider2D? box;
    private int mask;
    private Transform? owner, normal, close, wall;
    private Vector2 offset, lastOrigin, lastCamera;
    private int lastDirection;
    private float nextCheck;
    private FsmFloat? speed;
    private string? water;
    private float z;
    internal readonly Route Path = new();

    // The prefab's PlayMaker actions aren't loaded before the first shot.
    // Measurements from its Init, DL, DR and Floor Impact states on 1.1.33502.
    // Refresh these values from the real, already loaded FSM on launch.
    private float left = 195f, right = 345f, life = 1;
    private int minimum = 2;
    private Rules policy = new Rules
    {
        Known = true, DiagonalAfterImpact = true, KeepSlideVelocity = true, CounterLimit = 1, CounterDelta = -1,
        ImpactThreshold = 0, TimeoutThreshold = -1, Decay = 1
    };

    internal void Observe(PlayMakerFSM fsm, Rules actual)
    {
        if (!actual.Known) return;
        policy = actual;
        foreach (var state in fsm.FsmStates)
        {
            if (!state.ActionsLoaded || !(state.Name is "Init" or "DL" or "DR")) continue;
            foreach (var action in state.Actions)
            {
                if (action == null || !action.Enabled) continue;
                if (action is SetFloatValue timer && timer.floatVariable?.Name == "Life Timer")
                    life = timer.floatValue.Value;
                if (action is SetIntValue count && count.intVariable?.Name == "Bounce Min")
                    minimum = count.intValue.Value;
                if (action is ConvertBoolToFloat angle && angle.floatVariable?.Name == "Angle" &&
                    angle.boolVariable?.Name == "Has Bounced")
                {
                    if (state.Name == "DL") left = angle.falseValue.Value;
                    if (state.Name == "DR") right = angle.falseValue.Value;
                }
            }
        }
        Invalidate();
    }

    internal void Invalidate() { nextCheck = 0; Path.Count = 0; }
    internal void Reset()
    {
        Invalidate();
        terrain.Release();
        owner = normal = wall = close = null;
        tool = null; box = null; speed = null;
    }

    private bool Bind(ToolItem item, Transform hero)
    {
        if (owner == hero && tool == item && box && normal && close && wall) return true;
        Reset();
        var usage = item.Usage;
        var prefab = usage.ThrowPrefab;
        if (!prefab || !prefab.TryGetComponent<ConchProjectileCollision>(out var collision) ||
            !prefab.TryGetComponent<BoxCollider2D>(out var shape)) return false;
        var layer = typeof(ConchProjectileCollision).GetField("layer", BindingFlags.Instance | BindingFlags.NonPublic);
        if (!(layer?.GetValue(collision) is int n) || n < 0 || n > 31) return false;
        mask = 1 << n;
        foreach (var fsm in prefab.GetComponents<PlayMakerFSM>())
        {
            if (fsm.FsmName != "Control") continue;
            speed = fsm.FsmVariables.FindFsmFloat("Speed");
            water = fsm.FsmVariables.FindFsmString("Water Tag")?.Value ?? "";
            break;
        }
        if (speed == null) return false;
        normal = hero.Find("Throw Point");
        close = hero.Find("Throw Point C");
        wall = hero.Find("Throw Point Wall");
        if (!normal || !close || !wall) return false;
        offset = usage.ThrowOffset;
        box = shape;
        tool = item;
        owner = hero;
        return true;
    }

    internal bool Predict(Camera camera, Options settings)
    {
        var gm = GameManager.SilentInstance;
        if (!gm || !gm.ui || gm.isPaused || gm.IsInSceneTransition ||
            gm.GameState != GlobalEnums.GameState.PLAYING || gm.ui.uiState != GlobalEnums.UIState.PLAYING ||
            !ToolItemManager.SilentInstance) return false;
        var hero = HeroController.SilentInstance;
        if (!hero || !hero.isActiveAndEnabled || !hero.acceptingInput) return false;
        var state = hero.cState;
        if (state == null || state.dead || state.transitioning || state.isPaused) return false;
        if (!tool) tool = ToolItemManager.GetToolByName(ItemName);
        if (!tool || !tool!.IsEquipped) return false;
        return PredictFrom(tool, hero.transform, state.facingRight, state.wallSliding, camera, settings);
    }

    internal bool PredictFrom(ToolItem item, Transform hero, bool facingRight, bool sliding, Camera camera, Options settings)
    {
        if (!Bind(item, hero)) return false;
        var world = SceneManager.GetActiveScene().GetPhysicsScene2D();
        if (!world.IsValid()) return false;

        // Match HeroController.ThrowTool, including the obstruction fallback and
        // wall slide reversal. The game's independent +/-0.1 Y jitter is centred.
        var point = sliding ? wall! : normal!;
        var near = close!;
        var direction = near.TransformDirection(sliding ? Vector3.right : Vector3.left);
        float distance = Mathf.Abs(near.position.x - point.position.x);
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(8448); // The game's close-throw obstruction mask (8 and 13).
        if (distance > 0 && world.Raycast(near.position, direction, distance, filter, closeHits) > 0)
            point = near;
        var spawn = point.TransformPoint(new Vector3(sliding ? -offset.x : offset.x, offset.y));
        z = spawn.z - .08f;
        Vector2 origin = (Vector2)spawn + box!.offset;
        Vector2 center = camera.transform.position;
        int sign = facingRight != sliding ? 1 : -1;
        if (sign == lastDirection && Time.time < nextCheck &&
            (lastOrigin - origin).sqrMagnitude < .000001f && (center - lastCamera).sqrMagnitude < .001f)
            return Path.Count > 1;
        float radians = (sign > 0 ? right : left) * Mathf.Deg2Rad;
        float step = Time.fixedDeltaTime;
        var flight = new Flight
        {
            Position = origin.Core(), Velocity = new V(Mathf.Cos(radians), Mathf.Sin(radians)) * speed!.Value,
            Timer = life - step * policy.Decay, Step = step, Min = minimum, Policy = policy,
            MaxTurns = settings.MaxTurns.Value, MaxLength = settings.Range.Value, DiscreteUpdates = true,
            View = new View(center.Core(), GlobalSettings.Gameplay.ToolCameraDistanceBreak)
        };
        terrain.Bind(box, mask, null, default, true, world, water);
        Predictor.Solve(terrain, flight, Path);
        lastCamera = center;
        lastDirection = sign;
        lastOrigin = origin;
        nextCheck = Time.time + settings.Refresh.Value;
        return Path.Count > 1;
    }

    internal void Draw(Overlay overlay)
    {
        if (Path.Count > 1) overlay.Add(Path, z, Path.Points[0].Unity());
    }
}
