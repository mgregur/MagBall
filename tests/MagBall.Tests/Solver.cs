using System.Numerics;
using MagBall.Core;

namespace MagBall.Tests;

/// <summary>
/// Plays a level by trying many moves at once. It may change its mind only at fixed intervals, so a
/// solution never depends on faster reactions than that.
/// </summary>
public static class Solver
{
    private const float TimeLimit = 25f;

    // Positions kept per combination of things collected, so one busy combination can't crowd out the rest.
    private const int Breadth = 1200;

    /// <summary>Whether grabbing one anchor once and letting go at some moment is enough to finish.</summary>
    public static bool OneSwingIsEnough(Level level)
    {
        foreach (float wait in Waits(level))
        {
            World start = WaitingWorld(level, wait);
            for (int anchor = 0; anchor < level.Anchors.Count; anchor++)
            {
                if (!InRange(start, anchor)) continue;
                World held = start.Clone();
                held.TryAttach(held.AnchorPosition(anchor));
                while (held.Attached is not null && held.Status == Status.Playing && held.Time < 8f)
                {
                    held.Step();
                    World released = held.Clone();
                    released.Release();
                    while (released.Status == Status.Playing && released.Time < 20f) released.Step();
                    if (released.Status == Status.Won) return true;
                }
                if (held.Status == Status.Won) return true;
            }
        }
        return false;
    }

    /// <summary>Whether it makes a difference when something happens, because a mine or an anchor moves.</summary>
    private static bool Moves(Level level) => level.Hazards.Any(h => h.Travel != Vector2.Zero) || level.Anchors.Any(a => a.Moves);

    /// <summary>Moments to start a run at. Where things move, the fastest run can depend on it.</summary>
    private static float[] Waits(Level level) => Moves(level) ? [0f, 0.7f, 1.4f, 2.1f, 2.8f, 3.5f] : [0f];

    private static World WaitingWorld(Level level, float seconds)
    {
        var world = new World(level, new Tuning());
        for (float time = 0; time < seconds; time += World.StepSeconds) world.Step();
        return world;
    }

    private static bool InRange(World world, int anchor) =>
        Vector2.Distance(world.AnchorPosition(anchor), world.Position) <= world.Tuning.Range;

    /// <summary>
    /// The best time in hundredths of several searches with decisions every 0.1 s, or 0.2 s to look further ahead. One
    /// search only keeps a random part of what it finds, so it can miss the fastest route.
    /// </summary>
    /// <param name="goodEnough">Stops searching once a time this short is found.</param>
    public static int? FindFastest(Level level, int goodEnough = 0)
    {
        int? best = null;
        for (int seed = 1; seed <= 4; seed++)
        {
            foreach (float wait in Waits(level))
            {
                // Collecting the coins as well keeps other attempts alive, which sometimes leads to a faster route.
                foreach ((bool withAllCoins, float moveSeconds) in new[] { (false, 0.1f), (true, 0.1f), (false, 0.2f) })
                {
                    if (FindSolution(level, withAllCoins, moveSeconds, seed, wait) is not { } time) continue;
                    best = Math.Min(best ?? int.MaxValue, time);
                    if (best <= goodEnough) return best;
                }
            }
        }
        return best;
    }

    /// <summary>Returns the shortest time found to the exit in hundredths, or null if there is no way.</summary>
    /// <param name="moveSeconds">Time between decisions. Longer means the level forgives sloppier timing.</param>
    /// <param name="waitSeconds">How long to wait before the first grab.</param>
    public static int? FindSolution(Level level, bool withAllCoins, float moveSeconds, int seed = 1, float waitSeconds = 0f)
    {
        int stepsPerMove = (int)MathF.Round(moveSeconds / World.StepSeconds);
        // Without coins to tell them apart, more of the attempts can go into finding the exit.
        if (!withAllCoins) level = level with { Coins = [] };
        bool moves = Moves(level);
        var random = new Random(seed);
        var seen = new HashSet<(int, int, int, int, int, long, int, int)>();
        var current = new List<World> { WaitingWorld(level, waitSeconds) };

        for (float time = 0; time < TimeLimit && current.Count > 0; time += moveSeconds)
        {
            var next = new Dictionary<long, List<World>>();
            // Half the cores keeps the computer usable. AsOrdered keeps the outcome the same on every run.
            var results = current.AsParallel().AsOrdered()
                .WithDegreeOfParallelism(Math.Max(1, Environment.ProcessorCount / 2))
                .SelectMany(world => Moves(world, stepsPerMove))
                .Where(result => result.Status != Status.Lost);
            int? fastest = null;
            foreach (World result in results)
            {
                if (result.Status == Status.Won)
                {
                    if (result.CoinsCollected == level.Coins.Count) fastest = Math.Min(fastest ?? int.MaxValue, result.Hundredths);
                    continue;
                }
                if (!seen.Add(Key(result, moves))) continue;

                long items = Items(result);
                if (!next.TryGetValue(items, out List<World>? group)) next[items] = group = [];
                group.Add(result);
            }
            if (fastest is not null) return fastest; // every later move ends later

            // Drop attempts that have fallen well behind on coins.
            int best = next.Values.Select(g => g[0].CoinsCollected).DefaultIfEmpty().Max();
            current = [];
            foreach (List<World> group in next.Values.Where(g => g[0].CoinsCollected >= best - 1))
            {
                World[] kept = [.. group];
                random.Shuffle(kept);
                current.AddRange(kept.Take(Breadth));
            }
        }
        return null;
    }

    private static IEnumerable<World> Moves(World world, int steps)
    {
        for (int burn = 0; burn <= (world.Nitro > 0 ? 1 : 0); burn++)
        {
            if (world.Status != Status.Ready) yield return Play(world, null, burn == 1, steps);
            for (int anchor = 0; anchor < world.Level.Anchors.Count; anchor++)
            {
                bool possible = world.Attached is { } attached ? attached == anchor : InRange(world, anchor);
                if (possible) yield return Play(world, anchor, burn == 1, steps);
            }
        }
    }

    private static World Play(World from, int? anchor, bool burn, int steps)
    {
        World world = from.Clone();
        if (anchor is { } index) world.TryAttach(world.AnchorPosition(index));
        else world.Release();
        world.NitroHeld = burn;
        for (int i = 0; i < steps; i++) world.Step();
        return world;
    }

    private static long Items(World world)
    {
        long bits = 0;
        for (int i = 0; i < world.Level.Coins.Count; i++) bits = bits << 1 | (world.IsCoinCollected(i) ? 1L : 0);
        for (int i = 0; i < world.Level.NitroPickups.Count; i++) bits = bits << 1 | (world.IsPickupCollected(i) ? 1L : 0);
        for (int i = 0; i < world.Level.Walls.Count; i++) bits = bits << 1 | (world.IsBroken(i) ? 1L : 0);
        return bits;
    }

    /// <summary>Attempts with the same key are treated as equal. Where things move, the moment matters too.</summary>
    private static (int, int, int, int, int, long, int, int) Key(World world, bool moves)
    {
        long state = Items(world);
        for (int i = 0; i < world.Level.Portals.Count; i++) state = state << 1 | (world.IsResting(i) ? 1L : 0);
        return (
            (int)MathF.Round(world.Position.X / 0.3f), (int)MathF.Round(world.Position.Y / 0.3f),
            (int)MathF.Round(world.Velocity.X / 1.5f), (int)MathF.Round(world.Velocity.Y / 1.5f),
            world.Attached ?? -1, state, (int)MathF.Round(world.Nitro * 5), moves ? (int)(world.Time * 2) : 0);
    }
}
