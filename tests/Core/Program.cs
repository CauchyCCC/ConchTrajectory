using ConchTrajectory.Core;

var tests = new Suite();
tests.Run();

sealed class Board(float distance, Side side, int events = 0) : ITerrain
{
    public int Queries;
    public bool Sweep(V from, V unit, float speed, float step, float range, out Contact contact)
    {
        Queries++;
        contact = new Contact(from + unit * distance, distance, distance / speed, side, events: events);
        return !(distance > range);
    }
}

sealed class SlopeEnd : ITerrain
{
    public int Queries;
    public bool Sweep(V from, V unit, float speed, float step, float range, out Contact contact)
    {
        ++Queries;
        contact = new Contact(from + unit * speed, speed, 1, Side.None, detached: true);
        return Queries == 1;
    }
}

sealed class Water : ITerrain
{
    public bool Sweep(V from, V unit, float speed, float step, float range, out Contact contact)
    {
        contact = new Contact(from + unit * speed * step, speed * step, step, Side.None, terminal: true);
        return true;
    }
}

sealed class Suite
{
    private readonly Route route = new();
    private int passed;
    private static Flight Make() => new()
    {
        Position = default, Velocity = new V(1, 0), Timer = 1.75f, Step = .02f, MaxLength = 110f, Min = 2,
        MaxTurns = 24, Policy = new Rules { Known = true, CounterDelta = -1, CounterLimit = 1,
            Decay = 1, ImpactThreshold = 0, TimeoutThreshold = -1 }
    };

    private void Assert(bool ok, string name)
    {
        if (!ok) throw new Exception("FAILED " + name);
        passed++;
        Console.WriteLine("ok  " + name);
    }

    private bool Point(int i, float x, float y, float tolerance = .0001f) =>
        (route.Points[i] - new V(x, y)).Length2 < tolerance * tolerance;

    public void Run()
    {
        const float fade = PathFade.DefaultStrength;
        Assert(PathFade.Alpha(200, 0, fade) == 200 && PathFade.Alpha(200, 3, fade) == 200,
            "full strength nearest to shell");
        Assert(PathFade.Alpha(200, 18, fade) == 100 && PathFade.Alpha(200, 36, fade) == 40 &&
            PathFade.Alpha(200, 400, fade) == 40, "default midpoint and far opacity floor");
        Assert(PathFade.Alpha(197, 400, 0) == 197 && PathFade.Alpha(197, 36, 1) == 0 &&
            PathFade.Alpha(0, 0, fade) == 0, "uniform, full fade and transparent profiles");
        Assert(PathFade.NextStop(0) == 3 && PathFade.NextStop(3) == 18 && PathFade.NextStop(18) == 36 &&
            float.IsPositiveInfinity(PathFade.NextStop(36)), "fade stops advance exactly once");
        for (int level = 0; level <= 20; level++)
        {
            float prior = 1;
            for (int i = 0; i <= 4000; i++)
            {
                float value = PathFade.Factor(i * .1f, level / 20f);
                if (value < 0 || value > prior || prior - value > .0042f)
                    throw new Exception("Discontinuous or non-monotonic fade");
                prior = value;
            }
        }
        Assert(true, "continuous fade across all 21 menu strengths");
        var board = new Board(1, Side.Wall);
        var f = Make();
        Predictor.Solve(board, f, route);
        Assert(route.Count == 3 && route.Reason == End.Break && route.Turns[1] == Side.Wall &&
               route.Turns[2] == Side.None && Point(1, 1, 0) && Point(2, 0, 0), "break on second touch, no terminal dot");
        f.Min = 0; f.Timer = 2.5f;
        Predictor.Solve(board, f, route);
        Assert(route.Count == 4 && route.Reason == End.Break, "counter exhausted before lifetime");
        f = Make(); f.Min = 8; f.Timer = -.25f;
        Predictor.Solve(board, f, route);
        Assert(route.Count == 2 && route.Reason == End.Timer && Point(1, .75f, 0), "hard timeout precedes minimum");
        f = Make(); f.Min = 5; f.Timer = -.05f;
        Predictor.Solve(new Board(.13f, Side.Wall), f, route);
        Assert(route.Count == 6 && route.Reason == End.Break, "extend bounces uses current counter");
        f = Make(); f.Timer = .98f; f.Min = 1;
        Predictor.Solve(board, f, route);
        Assert(route.Turns[1] == Side.Wall, "strict less-than at timer zero");
        f = Make(); f.Velocity = new V(3, 4); f.MaxLength = 7; f.Timer = 10;
        Predictor.Solve(new Board(5, Side.FloorOrRoof), f, route);
        Assert(Point(1, 3, 4) && Point(2, 4.2f, 2.4f) && route.Reason == End.Range, "vertical flip preserves x");
        Predictor.Solve(new Board(5, Side.Corner), f, route);
        Assert(Point(2, 1.8f, 2.4f) && route.Turns[1] == Side.Corner, "corner flips both axes");
        f = Make(); f.Timer = 10; f.Velocity = new V(.96592583f, -.25881905f) * 35;
        f.Policy.DiagonalAfterImpact = true; f.MaxLength = 3;
        Predictor.Solve(new Board(2, Side.Wall), f, route);
        Assert(Point(1, 1.931852f, -.517638f) && Point(2, 1.224745f, -1.224745f),
            "Conchcutter goes from 15 degrees to 45 degrees at wall");
        Predictor.Solve(new Board(2, Side.FloorOrRoof), f, route);
        Assert(Point(2, 2.638959f, .189469f), "Conchcutter floor sends it up at 45 degrees");
        Predictor.Solve(new Board(2, Side.Corner), f, route);
        Assert(Point(2, 1.224745f, .189469f), "Conchcutter corner changes both signs");
        f.View = new View(new V(-1, 2), 5f);
        f.Position = new V(-2, 5); f.Velocity = new V(35, 0); f.MaxLength = 110;
        Predictor.Solve(new Board(12, Side.Wall), f, route);
        Assert(route.Reason == End.Camera && Point(1, 3, 5), "off-centre circular tool range");
        f.Position = new V(-1, 7);
        Predictor.Solve(new Board(12, Side.Wall), f, route);
        Assert(route.Reason == End.Camera && route.Count == 1, "tool at tangent is at range limit");
        f.Position = new V(-1, 2); f.Timer = -.9f;
        Predictor.Solve(new Board(12, Side.Wall), f, route);
        Assert(route.Reason == End.Timer && Point(1, 2.5f, 2), "tool times out before camera range");
        Predictor.Solve(new Water(), f, route);
        Assert(route.Reason == End.Break && Point(1, -.3f, 2) && route.Count == 2 &&
            route.Turns[1] == Side.None, "water stops the tool without a bounce marker");
        f = Make(); f.Timer = 10; f.Velocity = new V(3, -4); f.RequestedVelocity = new V(4, -3); f.MaxLength = 7.5f;
        Predictor.Solve(new SlopeEnd(), f, route);
        Assert(Point(1, 3, -4) && Point(2, 5, -5.5f) && route.Turns[1] == Side.None &&
               route.Reason == End.Range, "leaving a slope resumes velocity without a bounce marker");
        f.Policy.KeepSlideVelocity = true;
        Predictor.Solve(new SlopeEnd(), f, route);
        Assert(Point(2, 4.5f, -6) && route.Turns[1] == Side.None,
            "tool keeps the projected tangent after leaving a slope");
        f.Policy.KeepSlideVelocity = false;
        Predictor.Solve(new Board(5, Side.Wall), f, route);
        Assert(Point(2, 1, -5.5f) && route.Turns[1] == Side.Wall, "wall after sliding flips commanded velocity");
        f.RequestedVelocity = new V(float.PositiveInfinity,0);
        Predictor.Solve(new Board(5, Side.Wall), f, route);
        Assert(Point(2, 1.5f, -6), "invalid commanded velocity falls back to current motion");
        f = Make(); f.Timer = -.1f; f.Min = 2;
        Predictor.Solve(new Board(.2f, Side.Corner), f, route);
        Assert(route.Count == 2 && route.Reason == End.Break && route.Turns[1] == Side.None, "two corner events consume two counters");
        f.Min = 3;
        Predictor.Solve(new Board(.2f, Side.FloorOrRoof, 3), f, route);
        Assert(route.Count == 2 && route.Reason == End.Break, "two collider callbacks can consume three counters");
        f = Make(); f.Timer = 5; f.Velocity = new V(3,4); f.MaxLength = 7.5f;
        Predictor.Solve(new Board(5, Side.FloorOrRoof, 3), f, route);
        Assert(Point(2, 4.5f, 2f), "two opposite wall flips leave the horizontal heading unchanged");
        f = Make(); f.Policy.Known = false;
        Predictor.Solve(board, f, route);
        Assert(route.Count == 2 && route.Reason == End.Contact, "unknown FSM degrades to one segment");
        f = Make(); f.MaxTurns = 0;
        Predictor.Solve(board, f, route);
        Assert(route.Count == 2 && route.Reason == End.Contact, "configurable one segment");
        f = Make(); f.Timer = 200; f.MaxLength = 1000; f.MaxTurns = int.MaxValue;
        Predictor.Solve(board, f, route);
        Assert(route.Count == Route.Capacity + 2 && route.Reason == End.Limit, "bounded path buffer");
        f = Make(); f.View = new View(new V(0, 0), new V(5, 3)); f.Velocity = new V(-5, -5);
        Predictor.Solve(new Board(20, Side.Wall), f, route);
        Assert(route.Reason == End.Camera && Point(1, -3, -3), "camera clips diagonal");
        f.Position = new V(5.1f, 1);
        Predictor.Solve(board, f, route);
        Assert(route.Count == 1 && route.Reason == End.Camera, "outside camera");
        f = Make(); f.Velocity = new V(0, 5); f.View = new View(new V(0, 0), new V(5, 3));
        Predictor.Solve(new Board(20, Side.Wall), f, route);
        Assert(Point(1, 0, 3) && route.Reason == End.Camera, "vertical ray has no horizontal division");
        f.DiscreteUpdates = true;
        Predictor.Solve(new Board(3.05f, Side.Wall), f, route);
        Assert(route.Reason == End.Break && route.Turns[1] == Side.None && Point(1, 0, 3.05f),
               "same-tick impact before camera break");
        Predictor.Solve(new Board(3.2f, Side.Wall), f, route);
        Assert(route.Reason == End.Camera && Point(1, 0, 3), "later collisions outside camera are ignored");
        f.ViewDelay = .01f; f.Position = new V(0,3.002f);
        Predictor.Solve(new Board(.05f, Side.Wall), f, route);
        Assert(route.Reason == End.Break && Point(1, 0, 3.052f), "interpolated camera check can trail the body by one tick");
        f.Position = new V(0,3.2f);
        Predictor.Solve(new Board(.05f, Side.Wall), f, route);
        Assert(route.Reason == End.Camera && route.Count == 1, "interpolation cannot revive distant bodies");
        f.ViewDelay = 0; f.Position = default;
        f.Timer = -.996f; f.Min = 1;
        Predictor.Solve(new Board(.05f, Side.Wall), f, route);
        Assert(route.Reason == End.Break && Point(1, 0, .05f), "collision during final step before timeout");
        Predictor.Solve(new Board(.2f, Side.Wall), f, route);
        Assert(route.Reason == End.Timer && Point(1, 0, .1f), "timeout stops on a fixed step");
        f = Make(); f.Velocity = new V(0, 0);
        Predictor.Solve(board, f, route);
        Assert(route.Count == 1 && route.Reason == End.Inactive, "zero velocity");
        f.Velocity = new V(float.NaN, 1);
        Predictor.Solve(board, f, route);
        Assert(route.Count == 1, "non-finite velocity suppressed");
        f = Make(); f.Timer = -1;
        Predictor.Solve(board, f, route);
        Assert(route.Count == 1 && route.Reason == End.Timer, "expired life");
        f = Make(); f.Position = new V(2, 1);
        Predictor.Solve(new Board(0, Side.Wall), f, route);
        Assert(route.Count == 1 && route.Reason == End.Uncertain, "no overlap loop");
        Predictor.Solve(new Board(float.NaN, Side.Wall), f, route);
        Assert(route.Count == 1 && route.Reason == End.Uncertain, "corrupt cast result");
        Predictor.Solve(new Board(.5f, Side.None), f, route);
        Assert(route.Count == 2 && route.Reason == End.Uncertain, "no invented surface normal");
        Predictor.Solve(board, f, route);
        Assert(route.Trim(new V(2.4f, 1), .01f) && Point(0, 2.4f, 1) && Point(1, 3, 1), "trim only the first leg");
        Assert(!route.Trim(new V(2.5f, 1.2f), .01f), "sideways movement invalidates cache");
        Assert(!route.Trim(new V(2, 1), .01f), "reversal invalidates cache");
        Assert(!route.Trim(new V(3.1f, 1), .01f), "overshoot invalidates cache");

        // Invariants over a reproducible mix of timers, speeds, counters and camera limits.
        var random = new Random(701);
        const int runs = 20000;
        for (int k = 0; k < runs; ++k)
        {
            f = Make();
            f.Timer = 4 * random.NextSingle() - 1;
            f.Min = random.Next(-5, 10);
            f.MaxLength = random.NextSingle() * 100;
            f.MaxTurns = random.Next(0, 81);
            f.Velocity = new V(random.NextSingle() * 80 - 40, random.NextSingle() * 80 - 40);
            bool cutter = (k & 1) != 0;
            f.Policy.DiagonalAfterImpact = cutter;
            f.View = cutter ? new View(default, 13f) : new View(default, new V(19, 13));
            var world = new Board(.02f + random.NextSingle() * 8, (Side)random.Next(1, 4));
            Predictor.Solve(world, f, route);
            if (world.Queries > Route.Capacity + 1 || route.Count > Math.Min(f.MaxTurns, Route.Capacity) + 2)
                throw new Exception("Iteration bound violated");
            float distance = 0;
            for (int i = 1; i < route.Count; ++i)
            {
                V p = route.Points[i];
                if (!p.IsValid || MathF.Abs(p.X) > 19.0001f || MathF.Abs(p.Y) > 13.0001f ||
                    (cutter && p.Length2 > 13.0001f * 13.0001f))
                    throw new Exception("Point outside view");
                distance += MathF.Sqrt((p - route.Points[i - 1]).Length2);
            }
            if (distance > f.MaxLength + .001f) throw new Exception("Total length outside limit");
        }
        Assert(true, $"{runs} randomized bounds checks");
        // Warm up JIT and assert the allocation-free path under repeated use.
        f = Make();
        for (int i = 0; i < 100; ++i) Predictor.Solve(board, f, route);
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10000; ++i) Predictor.Solve(board, f, route);
        long diff = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Assert(diff == 0, $"10000 solves, {diff} managed bytes");
        Console.WriteLine($"PASS {passed} checks");
    }
}
