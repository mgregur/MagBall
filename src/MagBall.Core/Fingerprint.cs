using System.Numerics;

namespace MagBall.Core;

/// <summary>
/// A short code for everything that decides how fast a level can be finished. Times and ghosts are saved with it, so
/// they can be dropped once the level or the physics have changed.
/// </summary>
public static class Fingerprint
{
    // Raise this when the formulas in World change. The values they use are included below.
    private const int Rules = 1;

    // Coins are left out on purpose, because they don't affect the time.
    public static string Of(Level level, Tuning tuning)
    {
        ulong hash = 14695981039346656037; // FNV-1a

        Add(Rules, World.StepSeconds, World.BallRadius, World.PickupRadius, World.ExitRadius,
            World.NitroCapacity, World.NitroPerPickup, World.BreakSpeed, World.Bounciness);
        Add(tuning.OrbitRadius, tuning.OrbitSpeed, tuning.Stiffness, tuning.Damping, tuning.MaxPull, tuning.Range,
            tuning.NitroPower, tuning.NitroTopSpeed);

        AddPoints([level.Start, level.LaunchVelocity, level.HalfSize]);
        AddPoints(level.Exit is { } exit ? [exit] : []);
        AddPoints([.. level.Anchors.Select(a => a.Center)]);
        AddPoints(level.NitroPickups);
        Add(level.Walls.Count);
        foreach (Wall wall in level.Walls) Add(wall.Center.X, wall.Center.Y, wall.Size.X, wall.Size.Y, wall.Breakable ? 1 : 0);
        Add(level.Hazards.Count);
        foreach (Hazard mine in level.Hazards)
            Add(mine.Center.X, mine.Center.Y, mine.Radius, mine.Travel.X, mine.Travel.Y, mine.Period);

        // Only added where they are used. Levels without them keep their code, and the player's times with it.
        if (level.Anchors.Any(a => a.Moves || a.Repels))
        {
            Add(1);
            foreach (Anchor anchor in level.Anchors) Add(anchor.Travel.X, anchor.Travel.Y, anchor.Period, anchor.Repels ? 1 : 0);
        }
        if (level.Anchors.Any(a => a.Repels)) Add(2, tuning.RepelPower, tuning.RepelTopSpeed);
        if (level.Wells.Count > 0)
        {
            Add(3, level.Wells.Count);
            foreach (Well well in level.Wells) Add(well.Center.X, well.Center.Y, well.Radius, well.Strength);
        }
        if (level.Portals.Count > 0)
        {
            Add(4, World.PortalRadius, level.Portals.Count);
            foreach (Portal portal in level.Portals) Add(portal.First.X, portal.First.Y, portal.Second.X, portal.Second.Y);
        }
        return hash.ToString("x16");

        // The count goes in too, so that moving a point from one list to the next makes a difference.
        void AddPoints(IReadOnlyList<Vector2> points)
        {
            Add(points.Count);
            foreach (Vector2 point in points) Add(point.X, point.Y);
        }

        void Add(params ReadOnlySpan<float> values)
        {
            foreach (float value in values)
                foreach (byte part in BitConverter.GetBytes(value)) hash = (hash ^ part) * 1099511628211;
        }
    }
}
