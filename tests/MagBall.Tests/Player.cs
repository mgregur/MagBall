using System.Numerics;
using MagBall.Core;

namespace MagBall.Tests;

/// <summary>
/// Stands in for a person, who knows a good route but misses every moment by a little. The solver proves that a level
/// can be finished, and this shows whether it forgives.
/// </summary>
public static class Player
{
    /// <summary>Seconds. Two out of three grabs and releases are closer to the intended moment than this.</summary>
    private const double TimingError = 0.04;

    /// <summary>Holding one anchor, or none, for a number of steps.</summary>
    private readonly record struct Move(int? Anchor, bool Burn, int Steps);

    private sealed record Plan(IReadOnlyList<Move> Moves, float Wait);

    /// <summary>The chance per attempt, from 0 to 1, to reach the exit within the time by the most forgiving route found.</summary>
    /// <param name="limit">In hundredths of a second.</param>
    /// <param name="coin">A coin that has to be collected on the way. The others don't matter.</param>
    public static double BestChance(Level level, int limit = int.MaxValue, int? coin = null)
    {
        level = level with { Coins = coin is { } index ? [level.Coins[index]] : [] };
        // A rough rating picks the promising plans. Those are then improved by moving single moments a little.
        var promising = FindPlans(level).AsParallel().AsOrdered().WithDegreeOfParallelism(HalfTheCores)
            .Select(plan => (Plan: plan, Rating: Rate(level, plan, 20, 1, limit)))
            .OrderByDescending(p => p.Rating).Take(10);
        return promising.AsParallel().WithDegreeOfParallelism(HalfTheCores)
            .Select(p => Chance(level, Improve(level, p.Plan, limit), 400, 3, limit))
            .DefaultIfEmpty().Max();
    }

    private static int HalfTheCores => Math.Max(1, Environment.ProcessorCount / 2);

    private static Plan Improve(Level level, Plan plan, int limit)
    {
        var random = new Random(5);
        var best = Rate(level, plan, 50, 2, limit);
        for (int i = 0; i < 60; i++)
        {
            Plan changed = plan with { Moves = [.. plan.Moves.Select(m => random.Next(2) == 0 ? m : m with { Steps = Math.Max(12, m.Steps + random.Next(-10, 11)) })] };
            var rating = Rate(level, changed, 50, 2, limit);
            if (rating.CompareTo(best) > 0) (plan, best) = (changed, rating);
        }
        return plan;
    }

    /// <summary>The chance first. Among plans that are all too slow, the shorter one is better.</summary>
    private static (double, int) Rate(Level level, Plan plan, int tries, int seed, int limit)
    {
        double chance = Chance(level, plan, tries, seed, limit);
        return (chance, chance > 0 ? 0 : -plan.Moves.Sum(m => m.Steps));
    }

    /// <summary>
    /// Plays at random the way people do: holds of at least a quarter of a second with flights in between. Every stage
    /// continues from what survived the one before, spread evenly over the anchors, directions and things collected.
    /// </summary>
    private static List<Plan> FindPlans(Level level)
    {
        const int enough = 150, perStage = 60;
        var random = new Random(9);
        var plans = new List<Plan>();
        // Where things move, some moments to start are better than others.
        bool moves = level.Hazards.Any(h => h.Travel != Vector2.Zero) || level.Anchors.Any(a => a.Moves);
        var states = new List<(World World, Plan Plan)>();
        for (float wait = 0; wait < (moves ? 6f : 0.1f); wait += 0.4f) states.Add((Waiting(level, wait), new Plan([], wait)));

        for (int stage = 0; stage < level.Anchors.Count + 4 && states.Count > 0 && plans.Count < enough; stage++)
        {
            var next = new Dictionary<(int, bool, long), List<(World, Plan)>>();
            int won = 0;
            for (int i = 0; i < 12000; i++)
            {
                (World from, Plan before) = states[random.Next(states.Count)];
                int anchor = random.Next(level.Anchors.Count);
                World world = from.Clone();
                Control(world, anchor, false);
                if (world.Attached != anchor) continue;

                var moveList = new List<Move>(before.Moves);
                Play(anchor, random.Next(30, 260));
                Vector2 offset = world.Position - world.AnchorPosition(anchor);
                bool counterClockwise = offset.X * world.Velocity.Y > offset.Y * world.Velocity.X;
                if (world.Status == Status.Playing) Play(null, random.Next(18, 200));

                Plan plan = before with { Moves = moveList };
                if (Reaches(world))
                {
                    if (won++ < perStage) plans.Add(plan);
                }
                if (world.Status != Status.Playing) continue;
                var key = (anchor, counterClockwise, Collected(world));
                if (!next.TryGetValue(key, out var list)) next[key] = list = [];
                if (list.Count < perStage) list.Add((world, plan));

                void Play(int? held, int steps)
                {
                    // With nitro in the tank, it may start or stop burning once along the way.
                    bool burn = world.Nitro > 0 && random.Next(2) == 0;
                    int change = world.Nitro > 0 ? random.Next(18, Math.Max(19, steps)) : steps;
                    foreach ((int count, bool burning) in new[] { (Math.Min(change, steps), burn), (steps - change, !burn) })
                    {
                        if (count <= 0 || world.Status != Status.Playing) continue;
                        Control(world, held, burning);
                        int step = 0;
                        while (step < count && world.Status == Status.Playing && (held is null || world.Attached is not null))
                        {
                            world.Step();
                            step++;
                        }
                        moveList.Add(new Move(held, burning, step));
                    }
                }
            }
            states = [.. next.Values.SelectMany(x => x)];
        }
        return plans;
    }

    private static double Chance(Level level, Plan plan, int tries, int seed, int limit)
    {
        // Where the ball should be at the end of each move. That is what a player looks at, so mistakes don't add up.
        var ends = new List<Vector2>();
        World ideal = Waiting(level, plan.Wait);
        foreach (Move move in plan.Moves)
        {
            Control(ideal, move.Anchor, move.Burn);
            for (int i = 0; i < move.Steps; i++) ideal.Step();
            ends.Add(ideal.Position);
        }

        var random = new Random(seed);
        int won = 0;
        for (int attempt = 0; attempt < tries; attempt++)
        {
            World world = Waiting(level, MathF.Max(0f, plan.Wait + Error() * World.StepSeconds));
            for (int i = 0; i < plan.Moves.Count && world.Status is Status.Ready or Status.Playing; i++)
            {
                Move move = plan.Moves[i];
                Control(world, move.Anchor, move.Burn);
                // Holding the button a little early is fine: the grab happens once the anchor is in range.
                for (int late = 0; move.Anchor is not null && world.Attached is null && late < 40 && world.Status == Status.Playing; late++)
                {
                    world.Step();
                    Control(world, move.Anchor, move.Burn);
                }
                if (move.Anchor is not null && world.Attached != move.Anchor) break;

                // Look for the right moment around the planned one, and miss it a little.
                const int around = 60;
                int early = Math.Max(0, move.Steps - around);
                bool last = i == plan.Moves.Count - 1;
                Coast(world, last ? 480 : early);
                if (!last) Coast(world, Math.Max(0, ClosestMoment(world, move.Steps - early + around, ends[i]) + Error()));
            }
            if (HasWon(world) && world.Hundredths <= limit) won++;
        }
        return (double)won / tries;

        int Error() => (int)Math.Round(120 * TimingError * Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(Math.Tau * random.NextDouble()));
    }

    private static void Coast(World world, int steps)
    {
        for (int step = 0; step < steps && world.Status == Status.Playing; step++) world.Step();
    }

    /// <summary>After how many of the next steps the ball comes closest to a place.</summary>
    private static int ClosestMoment(World world, int steps, Vector2 place)
    {
        World look = world.Clone();
        int best = 0;
        float nearest = float.MaxValue;
        for (int step = 1; step <= steps && look.Status == Status.Playing; step++)
        {
            look.Step();
            float distance = Vector2.Distance(look.Position, place);
            if (distance >= nearest) continue;
            nearest = distance;
            best = step;
        }
        return best;
    }

    private static World Waiting(Level level, float seconds)
    {
        var world = new World(level, new Tuning());
        for (float time = 0; time < seconds; time += World.StepSeconds) world.Step();
        return world;
    }

    private static void Control(World world, int? anchor, bool burn)
    {
        if (anchor is { } index) world.TryAttach(world.AnchorPosition(index));
        else world.Release();
        world.NitroHeld = burn;
    }

    private static bool Reaches(World world)
    {
        World coasting = world.Clone();
        for (int i = 0; i < 360 && coasting.Status == Status.Playing; i++) coasting.Step();
        return HasWon(coasting);
    }

    private static bool HasWon(World world) => world.Status == Status.Won && world.CoinsCollected == world.Level.Coins.Count;

    private static long Collected(World world)
    {
        long bits = world.CoinsCollected;
        for (int i = 0; i < world.Level.NitroPickups.Count; i++) bits = bits << 1 | (world.IsPickupCollected(i) ? 1L : 0);
        for (int i = 0; i < world.Level.Walls.Count; i++) bits = bits << 1 | (world.IsBroken(i) ? 1L : 0);
        return bits << 4 | (uint)Math.Min(world.Jumps, 15);
    }
}
