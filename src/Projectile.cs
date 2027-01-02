using System.Text;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using UnityEngine.SceneManagement;
using ConchTrajectory.Core;

namespace ConchTrajectory;

internal sealed class Projectile
{
    public ConchProjectileCollision Source = null!;
    private PlayMakerFSM fsm = null!;
    private Collider2D shape = null!;
    private Rigidbody2D body = null!;
    private ProjectileVelocityManager manager = null!;
    private int mask;
    private Vector2 direction, lastVelocity, lastSize, lastCenter;
    private bool interpolated;
    private Vector2 contactNormal;
    private Collider2D? contactCollider;
    private float contactStep = -1;
    private float next, lastTimer;
    private int lastMin;
    private FsmInt? counter;
    private FsmFloat? timer, speed, margin;
    private FsmVector2? fsmVelocity;
    private string? waterTag;
    private Rules rules;
    public bool Report, Active, Dirty;
    internal bool Returned { get; private set; }
    internal bool IsCutter { get; private set; }
    internal readonly Route Path = new();
    internal int LaunchScene { get; private set; }
    internal bool Alive => Active && Source && Source.isActiveAndEnabled && body && body.simulated &&
        shape && shape.enabled && (!fsm || fsm.isActiveAndEnabled);

    public void Bind(ConchProjectileCollision source, PlayMakerFSM control, Collider2D collider,
        Rigidbody2D rigidbody, ProjectileVelocityManager velocityManager)
    {
        Source = source; fsm = control; shape = collider; body = rigidbody; manager = velocityManager;
        Returned = false;
        // ToolBreakRangeHandler exists only on the player's shell. The name is
        // localised for the inventory, so do not classify by the visible name.
        IsCutter = source.TryGetComponent<ToolBreakRangeHandler>(out _);
        interpolated = body.interpolation == RigidbodyInterpolation2D.Interpolate;
        LaunchScene = SceneManager.GetActiveScene().handle;
        if (!fsm) return;
        var vars = fsm.FsmVariables;
        counter = vars.FindFsmInt("Bounce Min");
        timer = vars.FindFsmFloat("Life Timer");
        speed = vars.FindFsmFloat("Speed");
        margin = vars.FindFsmFloat("Camera Bound Margin");
        fsmVelocity = vars.FindFsmVector2("Velocity");
        waterTag = IsCutter ? vars.FindFsmString("Water Tag")?.Value ?? "" : null;
        rules = ReadRules();
        if (IsCutter) Plugin.Instance?.Aim.Observe(fsm, rules);
    }

    // Inspect actions already loaded by the game. Never create variables or load FSM states ourselves.
    private Rules ReadRules()
    {
        Rules policy = new Rules { DiagonalAfterImpact = IsCutter, KeepSlideVelocity = IsCutter };
        if (counter == null || timer == null) return policy;
        bool increment = false, min = false, time = false, all = false, decay = false, timeout = false;
        foreach (var state in fsm.FsmStates)
        {
            if (!state.ActionsLoaded || (state.Name != "Floor Impact" && state.Name != "UR")) continue;
            foreach (var action in state.Actions)
            {
                if (action == null || !action.Enabled) continue;
                switch (action)
                {
                    case SetVelocityAsAngle angle when state.Name == "UR":
                        policy.KeepSlideVelocity = !angle.everyFrame; break;
                    case IntAdd add when add.intVariable?.Name == "Bounce Min":
                        policy.CounterDelta = add.add.Value; increment = true; break;
                    case IntTestToBool test when test.int1?.Name == "Bounce Min" && test.lessThanBool?.Name == "Bounces Ended":
                        policy.CounterLimit = test.int2.Value; min = true; break;
                    case FloatTestToBool test when test.float1?.Name == "Life Timer" && test.lessThanBool?.Name == "Life Ended":
                        policy.ImpactThreshold = test.float2.Value; time = true; break;
                    case BoolAllTrue check when check.sendEvent?.Name == (IsCutter ? "BREAK" : "BOUNCE BREAK") && check.boolVariables.Length == 2:
                        string a = check.boolVariables[0].Name, b = check.boolVariables[1].Name;
                        all = (a == "Life Ended" && b == "Bounces Ended") || (a == "Bounces Ended" && b == "Life Ended");
                        break;
                    case FloatAdd add when add.floatVariable?.Name == "Life Timer" && add.everyFrame && add.perSecond:
                        policy.Decay = -add.add.Value; decay = policy.Decay > 0; break;
                    case FloatCompare compare when compare.float1?.Name == "Life Timer" && compare.lessThan?.Name == "BREAK":
                        policy.TimeoutThreshold = compare.float2.Value; timeout = true; break;
                }
            }
        }
        policy.Known = increment && min && time && all && decay && timeout;
        return policy;
    }

    public void Launch(Vector2 dir, int layerMask)
    {
        // LastTransition is set before the new state's OnEnter/SetDirection.
        // Wall and floor transitions also flip direction, but never set this flag.
        if (!IsCutter && !Returned && fsm)
            Returned = fsm.Fsm.LastTransition?.EventName is "TINK LEFT" or "TINK RIGHT" or "TINK UP" or "TINK DOWN";
        mask = layerMask; direction = dir;
        if (contactStep != Time.fixedTime) { contactNormal = default; contactCollider = null; }
        Active = Dirty = Report = true;
    }

    internal void NoteContact(Collider2D? other, Vector2 normal)
    {
        contactNormal = normal;
        contactCollider = other;
        contactStep = Time.fixedTime;
    }

    public void Clear()
    {
        Source = null!; fsm = null!; shape = null!; body = null!; manager = null!;
        counter = null; timer = null; speed = null; margin = null; fsmVelocity = null;
        rules = default; Active = Report = Returned = IsCutter = false; Path.Count = 0;
        contactStep = -1; contactNormal = default; contactCollider = null;
    }

    private Vector2 Velocity()
    {
        var actual = body.linearVelocity;
        Vector2 desired = manager ? manager.DesiredVelocity : default;
        // A glancing impact without a probe event can briefly deflect one
        // component against the active FSM quadrant. SetVelocityAsAngle restores
        // the desired vector on the following fixed tick.
        if (rules.Known && !rules.KeepSlideVelocity && contactStep == Time.fixedTime &&
            (actual.x * direction.x < 0 || actual.y * direction.y < 0) &&
            desired.x * direction.x > 0 && desired.y * direction.y > 0 &&
            actual.sqrMagnitude < desired.sqrMagnitude * .95f) return desired;
        if (contactStep == Time.fixedTime && contactNormal.sqrMagnitude > .99f)
        {
            float inward = Vector2.Dot(actual, contactNormal);
            if (inward < -.01f) actual -= contactNormal * inward;
        }
        if (actual.sqrMagnitude > .0001f &&
            (rules.KeepSlideVelocity || (Mathf.Abs(actual.x) > .001f && Mathf.Abs(actual.y) > .001f)))
            return actual;
        if (desired.sqrMagnitude > .0001f) return desired;
        var value = fsmVelocity?.Value ?? default;
        return value.sqrMagnitude > .0001f ? value : direction.normalized * (speed?.Value ?? 0);
    }

    internal void Predict(Terrain terrain, Options options, Camera? camera)
    {
        var bounds = shape.bounds;
        Vector2 position = bounds.center, size = bounds.size;
        Vector2 velocity = Velocity();
        Vector2 center = camera ? (Vector2)camera!.transform.position : default;
        int min = counter?.Value ?? 0;
        float life = timer?.Value ?? 0;
        bool nearExpiry = rules.Known && (Mathf.Abs(life - rules.ImpactThreshold) < .04f ||
            Mathf.Abs(life - rules.TimeoutThreshold) < .04f);
        if (!Dirty && !nearExpiry && Time.time < next && (lastVelocity - velocity).sqrMagnitude < .001f &&
            (lastSize - size).sqrMagnitude < .0001f && lastMin == min && life <= lastTimer + .01f &&
            (center - lastCenter).sqrMagnitude < .09f && Path.Trim(position.Core(), .045f)) return;

        terrain.Bind(shape, mask, contactStep == Time.fixedTime ? contactCollider : null, contactNormal,
            IsCutter, water: waterTag);
        float buffer = margin?.Value ?? 0;
        var limits = !camera ? default : IsCutter ? new View(center.Core(), GlobalSettings.Gameplay.ToolCameraDistanceBreak) :
            margin != null ? new View(center.Core(), new V(15 + buffer, 9 + buffer)) : default;
        // Timer updates are frame-based. Estimate how much game time remains until
        // the last Update preceding the next fixed tick, especially at high FPS.
        float step = Time.fixedDeltaTime;
        float phase = Mathf.Clamp((float)(Time.timeAsDouble - Time.fixedTimeAsDouble), 0, step);
        // SmoothDeltaTime can retain the scene/asset loading spike long after
        // frame time recovers. Never treat that spike as a full tick of lag.
        float lag = Mathf.Min(step, Mathf.Min(Time.deltaTime, Time.smoothDeltaTime)) * .5f;
        float lead = Mathf.Max(0, step - phase - lag);
        var flight = new Flight
        {
            Position = position.Core(), Velocity = velocity.Core(), Policy = rules, Min = min,
            RequestedVelocity = (contactStep == Time.fixedTime || rules.KeepSlideVelocity) && manager
                ? manager.DesiredVelocity.Core() : default,
            Timer = life - lead * rules.Decay, Step = step, View = limits, DiscreteUpdates = true,
            ViewDelay = interpolated ? lag : 0,
            MaxLength = options.Range.Value, MaxTurns = options.MaxTurns.Value
        };
        Predictor.Solve(terrain, flight, Path);
        lastSize = size; lastMin = min; lastTimer = life; lastVelocity = velocity; lastCenter = center;
        Dirty = false; next = Time.time + options.Refresh.Value;
    }

    internal void Draw(Overlay overlay)
    {
        if (Path.Count < 2) return;
        Vector3 visible = Source.transform.position;
        Vector2 start = Path.Points[0].Unity();
        if (interpolated)
        {
            // Physics queries operate on the simulated body, while the visible shell
            // can be up to one step behind. Offset only the rendered starting vertex.
            Vector2 shift = (Vector2)visible - body.position;
            if (shift.sqrMagnitude < 1) start += shift;
        }
        overlay.Add(Path, visible.z - .08f, start);
    }

    public string Describe()
    {
        var text = new StringBuilder(400);
        text.Append($"Direction {Source.GetInstanceID()} {Source.name} scene={Source.gameObject.scene.name} ");
        text.Append($"dir={direction} normal={contactNormal} mask={mask} rules={rules.Known} returned={Returned} cutter={IsCutter} ");
        if (shape) text.Append($"{shape.GetType().Name} {shape.bounds} ");
        if (body) text.Append($"v={body.linearVelocity} ");
        if (manager) text.Append($"desired={manager.DesiredVelocity} ");
        if (fsm)
        {
            text.Append($"{fsm.FsmName}.{fsm.ActiveStateName} ");
            var vars = fsm.FsmVariables;
            foreach (var v in vars.IntVariables) text.Append($"{v.Name}={v.Value} ");
            foreach (var v in vars.FloatVariables) text.Append($"{v.Name}={v.Value} ");
            foreach (var v in vars.BoolVariables) text.Append($"{v.Name}={v.Value} ");
            foreach (var v in vars.Vector2Variables) text.Append($"{v.Name}={v.Value} ");
        }
        return text.ToString();
    }
}
