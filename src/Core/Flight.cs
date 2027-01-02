using System;

namespace ConchTrajectory.Core;

internal readonly struct V
{
    public readonly float X, Y;
    public V(float x, float y) { X = x; Y = y; }
    public static V operator +(V a, V b) => new V(a.X + b.X, a.Y + b.Y);
    public static V operator -(V a, V b) => new V(a.X - b.X, a.Y - b.Y);
    public static V operator *(V a, float s) => new V(a.X * s, a.Y * s);
    public static float Dot(V a, V b) => a.X * b.X + a.Y * b.Y;
    public float Length2 => Dot(this, this);
    public bool IsValid => Finite(X) && Finite(Y);
    public static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
}

[Flags]
internal enum Side : byte { None = 0, Wall = 1, FloorOrRoof = 2, Corner = 3 }
internal enum End : byte { Inactive, Contact, Break, Timer, Camera, Range, Uncertain, Limit }

internal readonly struct View
{
    public readonly V Center, Half;
    private readonly float radius;
    public View(V center, V half) { Center = center; Half = half; radius = 0; }
    public View(V center, float radius) { Center = center; Half = default; this.radius = radius; }

    public bool Outside(V point) => radius > 0 ? (point - Center).Length2 >= radius * radius :
        Half.X > 0 && Half.Y > 0 &&
        (Math.Abs(point.X-Center.X) > Half.X || Math.Abs(point.Y-Center.Y) > Half.Y);

    public float ExitDistance(V position, V unit)
    {
        if (radius > 0)
        {
            V fromCenter = position - Center;
            float remaining = radius * radius - fromCenter.Length2;
            if (remaining <= 0) return 0;
            float along = V.Dot(fromCenter, unit);
            return (float)Math.Sqrt(along * along + remaining) - along;
        }
        if (Half.X <= 0 || Half.Y <= 0) return float.PositiveInfinity;
        V p = position - Center;
        if (Math.Abs(p.X) > Half.X || Math.Abs(p.Y) > Half.Y) return 0;
        float x = unit.X > 0 ? (Half.X - p.X) / unit.X :
                  unit.X < 0 ? (-Half.X - p.X) / unit.X : float.PositiveInfinity;
        float y = unit.Y > 0 ? (Half.Y - p.Y) / unit.Y :
                  unit.Y < 0 ? (-Half.Y - p.Y) / unit.Y : float.PositiveInfinity;
        return Math.Min(x, y);
    }
}

internal readonly struct Contact
{
    // Distance is the geometric cast result. Position includes the remainder of the collision tick.
    public readonly V Position;
    public readonly float Distance, Seconds;
    public readonly Side Axes;
    public readonly V Normal;
    public readonly bool Detached, Terminal;
    public readonly int Events;
    public static int CountEvents(Side axes) => axes == Side.Corner ? 2 : axes == Side.None ? 0 : 1;
    public Contact(V position, float distance, float seconds, Side axes, V normal = default,
        bool detached = false, int events = 0, bool terminal = false)
    {
        Position = position; Distance = distance; Seconds = seconds; Axes = axes; Normal = normal;
        Detached = detached; Terminal = terminal;
        Events = events > 0 ? events : CountEvents(axes);
    }
}

internal interface ITerrain
{
    bool Sweep(V from, V unit, float speed, float step, float range, out Contact contact);
}

internal struct Rules
{
    public bool Known, DiagonalAfterImpact, KeepSlideVelocity;
    public int CounterDelta, CounterLimit;
    public float ImpactThreshold, TimeoutThreshold, Decay;
}

internal struct Flight
{
    public V Position, Velocity, RequestedVelocity;
    public float Timer, Step, MaxLength, ViewDelay;
    public int Min, MaxTurns;
    public Rules Policy;
    public View View;
    public bool DiscreteUpdates;
}

internal sealed class Route
{
    internal const int Capacity = 64;
    internal readonly V[] Points = new V[Capacity + 2];
    internal readonly Side[] Turns = new Side[Capacity + 2];
    internal int Count;
    internal End Reason;

    internal void Reset(V start)
    {
        Count = 1; Points[0] = start; Turns[0] = Side.None; Reason = End.Inactive;
    }

    internal void Append(V position, Side turn)
    {
        Turns[Count] = turn;
        Points[Count++] = position;
    }

    internal bool Trim(V position, float tolerance)
    {
        if (Count < 2) return false;
        V leg = Points[1] - Points[0];
        V travel = position - Points[0];
        float remaining = V.Dot(Points[1] - position, leg);
        if (remaining <= 0 || leg.Length2 < 1e-8f) return false;
        float cross = leg.X * travel.Y - leg.Y * travel.X;
        if (cross * cross > tolerance * tolerance * leg.Length2) return false;
        if (V.Dot(travel, leg) < -tolerance * (float)Math.Sqrt(leg.Length2)) return false;
        Points[0] = position;
        return true;
    }
}

internal static class Predictor
{
    internal static void Solve(ITerrain world, Flight f, Route result)
    {
        V at = f.Position;
        result.Reset(at);
        if (!at.IsValid || !f.Velocity.IsValid || !V.Finite(f.Timer) || !V.Finite(f.MaxLength) ||
            !V.Finite(f.Step) || f.Step <= 0 || f.MaxLength <= 0) return;
        float speed = (float)Math.Sqrt(f.Velocity.Length2);
        if (speed < .001f || !V.Finite(speed)) return;
        V dir = f.Velocity * (1 / speed);
        float cruise = (float)Math.Sqrt(f.RequestedVelocity.Length2);
        bool resume = V.Finite(cruise) && cruise > .001f && V.Dot(f.RequestedVelocity, dir) > 0;
        V heading = resume ? f.RequestedVelocity * (1 / cruise) : dir;
        if (!resume) cruise = speed;
        var rule = f.Policy;
        bool known = rule.Known && rule.Decay > 0 && V.Finite(rule.Decay) && V.Finite(rule.TimeoutThreshold);
        int max = Math.Min(Route.Capacity, Math.Max(0, f.MaxTurns));
        for (int turn = 0; turn <= max; ++turn)
        {
            float range = f.MaxLength;
            End reason = End.Range;
            if (known)
            {
                float remaining = (f.Timer - rule.TimeoutThreshold) / rule.Decay;
                // Timer corresponds to the last regular Update before the next step.
                // A positive remainder, however short, lets that whole step run.
                if (f.DiscreteUpdates && remaining >= 0)
                    remaining = (1 + (float)Math.Floor(remaining / f.Step)) * f.Step;
                float lifeRange = speed * remaining;
                if (lifeRange <= range) { range = lifeRange; reason = End.Timer; }
            }
            float clip = f.View.ExitDistance(at, dir);
            float sweepRange = range;
            if (clip <= range)
            {
                // An impact can precede the camera check in the step that crosses the limit.
                float stride = speed * f.Step;
                float cutoff = clip;
                if (f.ViewDelay > 0)
                {
                    // Update reads the interpolated Transform. An impact instead checks
                    // the current position immediately on entering the next state.
                    float lag = Math.Min(f.Step, f.ViewDelay) * speed;
                    cutoff = clip > 0 ? clip + lag : f.View.ExitDistance(at - dir * lag, dir);
                }
                sweepRange = f.DiscreteUpdates && stride > 0
                    ? Math.Min(range, (1 + (float)Math.Floor(cutoff / stride)) * stride) : clip;
                range = clip > 0 ? clip : Math.Min(range, cutoff);
                reason = End.Camera;
            }
            if (range <= 0) { result.Reason = reason; return; }
            if (!world.Sweep(at, dir, speed, f.Step, sweepRange, out var hit))
            {
                result.Append(at + dir * range, Side.None);
                result.Reason = reason;
                return;
            }
            if (!hit.Position.IsValid || !V.Finite(hit.Distance) || hit.Distance < 0 ||
                hit.Distance > sweepRange + .001f || !V.Finite(hit.Seconds) || hit.Seconds <= 0 ||
                (hit.Position - at).Length2 < .000001f)
            {
                result.Reason = End.Uncertain;
                return;
            }
            at = hit.Position;
            result.Append(at, Side.None);
            if (hit.Terminal) { result.Reason = End.Break; return; }
            if (f.DiscreteUpdates && f.View.Outside(at))
            {
                result.Reason = hit.Axes == Side.None ? End.Camera : End.Break;
                return;
            }
            if (hit.Detached && known && turn < max)
            {
                // There is no Impact state on leaving a lip. Enemy FSMs restore the
                // requested velocity every tick. The cutter sets it only on entry,
                // so the physical tangent persists until the next actual bounce.
                f.Timer -= hit.Seconds * rule.Decay;
                f.MaxLength -= hit.Seconds * speed;
                if (!rule.KeepSlideVelocity) { dir = heading; speed = cruise; }
                else if (V.Dot(dir, hit.Normal) < -.001f && !Project(ref dir, ref speed, hit.Normal))
                {
                    result.Reason = End.Uncertain;
                    return;
                }
                continue;
            }
            if (!known || hit.Events == 0 || turn == max)
            {
                result.Reason = !known || max == 0 ? End.Contact : turn == max ? End.Limit : End.Uncertain;
                return;
            }

            // Collision callbacks run before PlayMaker's regular OnUpdate. Each successful re-entry
            // into a flying state also invokes FloatAdd.OnEnter (one extra fixed delta).
            float beforeImpact = f.Timer - Math.Max(0, hit.Seconds - f.Step) * rule.Decay;
            for (int i = 0; i < hit.Events; i++)
            {
                f.Min += rule.CounterDelta;
                if (beforeImpact < rule.ImpactThreshold && f.Min < rule.CounterLimit)
                {
                    result.Reason = End.Break;
                    return;
                }
                beforeImpact -= f.Step * rule.Decay;
                if (beforeImpact < rule.TimeoutThreshold) { result.Reason = End.Timer; return; }
            }
            result.Turns[result.Count - 1] = hit.Axes;
            f.Timer = beforeImpact - f.Step * rule.Decay;
            f.MaxLength -= hit.Seconds * speed;
            heading = new V((hit.Axes & Side.Wall) != 0 ? -heading.X : heading.X,
                            (hit.Axes & Side.FloorOrRoof) != 0 ? -heading.Y : heading.Y);
            // Conchcutter enters at 15 degrees below horizontal. Each impact
            // dispatches to one of four fixed 45-degree PlayMaker states.
            if (rule.DiagonalAfterImpact)
            {
                const float component = .70710678f;
                heading = new V(heading.X < 0 ? -component : component, heading.Y < 0 ? -component : component);
            }
            dir = heading;
            speed = cruise;
            // On steep slopes the axis change may still point into the same face. The
            // repeated normal is ignored by the game. Its actual motion follows the tangent.
            if (V.Dot(dir, hit.Normal) < -.001f && hit.Axes != Side.Corner &&
                Math.Abs(hit.Normal.X) > .001f && Math.Abs(hit.Normal.Y) > .001f &&
                !Project(ref dir, ref speed, hit.Normal))
            {
                result.Reason = End.Uncertain;
                return;
            }
        }
    }

    private static bool Project(ref V direction, ref float speed, V normal)
    {
        V tangent = direction - normal * V.Dot(direction, normal);
        float length = (float)Math.Sqrt(tangent.Length2);
        if (length < .001f) return false;
        speed *= length;
        direction = tangent * (1 / length);
        return true;
    }
}
