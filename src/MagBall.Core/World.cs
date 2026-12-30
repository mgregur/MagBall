using System.Numerics;

namespace MagBall.Core;

public enum Status
{
    /// <summary>The ball waits at the start until the first anchor is grabbed.</summary>
    Ready,
    Playing,
    Won,
    Lost,
}

/// <summary>The simulation. Works on a flat 2D plane and knows nothing about drawing or input.</summary>
public sealed class World
{
    public const float StepSeconds = 1f / 120f;
    public const float BallRadius = 0.4f;
    public const float PickupRadius = 0.35f;
    public const float CoinRadius = 0.45f;
    public const float ExitRadius = 1.5f;
    public const float PortalRadius = 0.8f;

    // Nitro is measured in seconds of burn time.
    public const float NitroCapacity = 3f;
    public const float NitroPerPickup = 1f;

    /// <summary>Breakable walls shatter when hit at this speed or more with nitro burning.</summary>
    public const float BreakSpeed = 14f;

    /// <summary>Share of the speed into a wall that is kept when bouncing off.</summary>
    internal const float Bounciness = 0.7f;

    // After a long stall (window drag, breakpoint) drop time instead of simulating it all at once.
    private const float MaxFrameSeconds = 0.1f;

    private bool[] _coins;
    private bool[] _pickups;
    private bool[] _broken;
    private Vector2?[] _arrivals; // per pair of portals: the end the ball came out of and hasn't left yet
    private bool _jumped; // through a portal, since the last point of the recording
    private int _steps;
    private int _clock; // like _steps, but also counts while waiting for the first grab, so mines keep drifting
    private float _unsimulated;
    private Vector2 _previousPosition;
    private float _spin; // +1 orbits counter-clockwise, -1 clockwise

    public World(Level level, Tuning tuning)
    {
        Level = level;
        Tuning = tuning;
        _coins = new bool[level.Coins.Count];
        _pickups = new bool[level.NitroPickups.Count];
        _broken = new bool[level.Walls.Count];
        _arrivals = new Vector2?[level.Portals.Count];
        Reset();
    }

    public Level Level { get; }
    public Tuning Tuning { get; }
    public Status Status { get; private set; }
    public Vector2 Position { get; private set; }
    public Vector2 Velocity { get; private set; }

    /// <summary>
    /// Index of the anchor holding the ball, or null while it coasts. The world also lets go by itself, when a repeller
    /// has pushed the ball out of range or the ball goes through a portal.
    /// </summary>
    public int? Attached { get; private set; }

    /// <summary>How often the ball went through a portal.</summary>
    public int Jumps { get; private set; }

    /// <summary>How often the ball bounced off a wall, and where and how fast it did so last.</summary>
    public int Hits { get; private set; }
    public Vector2 HitPosition { get; private set; }
    public float HitSpeed { get; private set; }

    /// <summary>Seconds since the first anchor was grabbed.</summary>
    public float Time => _steps * StepSeconds;

    /// <summary>
    /// The time as the player sees it: whole hundredths of a second, cut off. Everything that compares times uses
    /// this, so a shown 5.00 always earns a medal for 5.00.
    /// </summary>
    public int Hundredths => _steps * 5 / 6; // 120 steps are 100 hundredths

    /// <summary>Takes down the path of this run if set. A reset removes it.</summary>
    public Ghost? Recording { get; set; }

    public int CoinsCollected { get; private set; }

    /// <summary>Seconds of nitro left in the tank.</summary>
    public float Nitro { get; private set; }

    /// <summary>Whether the player is asking for nitro. It only burns if there is some in the tank.</summary>
    public bool NitroHeld { get; set; }

    public bool Burning => NitroHeld && Status == Status.Playing && Nitro > 0f;

    public bool IsCoinCollected(int coin) => _coins[coin];
    public bool IsPickupCollected(int pickup) => _pickups[pickup];
    public bool IsBroken(int wall) => _broken[wall];

    /// <summary>Whether a pair of portals does nothing, because the ball is still inside the end it came out of.</summary>
    public bool IsResting(int portal) => _arrivals[portal] is not null;

    public Vector2 AnchorPosition(int anchor) => Level.Anchors[anchor].PositionAt(_clock * StepSeconds);

    /// <summary>Ball position for drawing, blended between the last two physics steps.</summary>
    public Vector2 DrawPosition => Vector2.Lerp(_previousPosition, Position, _unsimulated / StepSeconds);

    /// <summary>How many steps into the run <see cref="DrawPosition"/> is.</summary>
    public float DrawSteps => MathF.Max(0f, _steps - 1 + _unsimulated / StepSeconds);

    /// <summary>Mine position for drawing, at the same moment as <see cref="DrawPosition"/>.</summary>
    public Vector2 DrawHazardPosition(int hazard) =>
        Level.Hazards[hazard].PositionAt((_clock - 1) * StepSeconds + _unsimulated);

    public Vector2 DrawAnchorPosition(int anchor) =>
        Level.Anchors[anchor].PositionAt((_clock - 1) * StepSeconds + _unsimulated);

    public void Reset()
    {
        Status = Status.Ready;
        Position = _previousPosition = Level.Start;
        Velocity = Vector2.Zero;
        Attached = null;
        Recording = null;
        CoinsCollected = 0;
        Jumps = 0;
        Hits = 0;
        Nitro = 0f;
        NitroHeld = false;
        Array.Clear(_coins);
        Array.Clear(_pickups);
        Array.Clear(_broken);
        Array.Clear(_arrivals);
        _jumped = false;
        _steps = 0;
        _clock = 0;
        _unsimulated = 0f;
    }

    /// <summary>An independent copy, for trying out moves without affecting this world.</summary>
    public World Clone()
    {
        var copy = (World)MemberwiseClone();
        copy._coins = [.. _coins];
        copy._pickups = [.. _pickups];
        copy._broken = [.. _broken];
        copy._arrivals = [.. _arrivals];
        copy.Recording = null;
        return copy;
    }

    /// <summary>Whether the ball is close enough to grab this anchor.</summary>
    public bool IsInRange(int anchor) => Vector2.Distance(AnchorPosition(anchor), Position) <= Tuning.Range;

    /// <summary>Of the anchors within range of the ball, the one closest to the cursor.</summary>
    public int? FindTarget(Vector2 cursor)
    {
        int? best = null;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < Level.Anchors.Count; i++)
        {
            if (!IsInRange(i)) continue;

            float distance = Vector2.DistanceSquared(AnchorPosition(i), cursor);
            if (distance >= bestDistance) continue;
            best = i;
            bestDistance = distance;
        }
        return best;
    }

    /// <summary>Grabs the best anchor for this cursor position. Keeps the current one if already attached.</summary>
    public bool TryAttach(Vector2 cursor)
    {
        if (Attached is not null) return true;
        if (Status is Status.Won or Status.Lost || FindTarget(cursor) is not { } target) return false;

        Attached = target;
        if (Status == Status.Ready)
        {
            Status = Status.Playing;
            Velocity = Level.LaunchVelocity;
        }

        // Orbit in whichever direction the ball is already passing the anchor.
        _spin = AngularSpeed(target) < 0f ? -1f : 1f;
        return true;
    }

    public void Release() => Attached = null;

    /// <summary>Runs as many fixed steps as fit in the elapsed time and carries the rest over.</summary>
    public void Advance(float frameSeconds)
    {
        _unsimulated += MathF.Min(frameSeconds, MaxFrameSeconds);
        while (_unsimulated >= StepSeconds)
        {
            _unsimulated -= StepSeconds;
            Step();
        }
    }

    public void Step()
    {
        _previousPosition = Position;
        if (Status is Status.Won or Status.Lost) return;
        if (Status == Status.Ready)
        {
            _clock++;
            return;
        }
        if (_steps % Ghost.StepsPerPoint == 0) RecordPoint();
        _steps++;

        // Velocity first, then position: this ordering keeps orbits stable.
        if (Attached is { } anchor)
            Velocity += (Level.Anchors[anchor].Repels ? RepelAcceleration(anchor) : OrbitAcceleration(anchor)) * StepSeconds;
        foreach (Well well in Level.Wells) Velocity += well.PullAt(Position) * StepSeconds;
        if (Burning) BurnNitro();
        Position += Velocity * StepSeconds;
        _clock++; // from here on, everything that moves is where it will be after this step

        HitWalls();
        UsePortals();
        if (Attached is { } held && Level.Anchors[held].Repels && Vector2.Distance(AnchorPosition(held), Position) > Tuning.Range) Release();
        Collect();

        if (MathF.Abs(Position.X) > Level.HalfSize.X || MathF.Abs(Position.Y) > Level.HalfSize.Y || TouchesHazard())
            Status = Status.Lost;
        else if (Level.Exit is { } exit && Vector2.Distance(exit, Position) < ExitRadius)
        {
            Status = Status.Won;
            RecordPoint();
        }
    }

    private void RecordPoint()
    {
        Recording?.Add(Position, _jumped);
        _jumped = false;
    }

    /// <summary>Speeds the ball up in the direction it is already moving.</summary>
    private void BurnNitro()
    {
        Nitro = MathF.Max(0f, Nitro - StepSeconds);
        float speed = Velocity.Length();
        if (speed < 0.0001f || speed >= Tuning.NitroTopSpeed) return;
        Velocity *= MathF.Min(speed + Tuning.NitroPower * StepSeconds, Tuning.NitroTopSpeed) / speed;
    }

    /// <summary>Straight away from the repeller, weaker with distance. Slowing down an approaching ball has no limit.</summary>
    private Vector2 RepelAcceleration(int anchor)
    {
        Vector2 offset = Position - AnchorPosition(anchor);
        float distance = offset.Length();
        Vector2 outward = distance > 0.0001f ? offset / distance : Vector2.UnitX;
        float outwardSpeed = Vector2.Dot(Velocity - AnchorVelocity(anchor), outward);

        float push = Tuning.RepelPower * MathF.Max(0f, 1f - distance / Tuning.Range);
        return outward * MathF.Min(push, MathF.Max(0f, Tuning.RepelTopSpeed - outwardSpeed) / StepSeconds);
    }

    /// <summary>
    /// A damped spring towards the ring, plus a push that brings the ball to orbit speed. All speeds are as seen from
    /// the anchor, so the ring travels along with one that moves.
    /// </summary>
    private Vector2 OrbitAcceleration(int anchor)
    {
        Vector2 offset = Position - AnchorPosition(anchor);
        Vector2 velocity = Velocity - AnchorVelocity(anchor);
        float distance = offset.Length();
        Vector2 outward = distance > 0.0001f ? offset / distance : Vector2.UnitX;
        Vector2 along = new Vector2(-outward.Y, outward.X) * _spin;
        float outwardSpeed = Vector2.Dot(velocity, outward);
        float alongSpeed = Vector2.Dot(velocity, along);

        float spring = Math.Clamp(Tuning.Stiffness * (Tuning.OrbitRadius - distance), -Tuning.MaxPull, Tuning.MaxPull);
        // The inward force a circular path needs. Without it the ball would settle outside the ring.
        float turning = alongSpeed * alongSpeed / MathF.Max(distance, Tuning.OrbitRadius);

        float drive = Tuning.Damping * (Tuning.OrbitSpeed - alongSpeed);
        // Don't let the orbit brake against the nitro. The extra speed fades once the burn ends.
        if (Burning) drive = MathF.Max(drive, 0f);

        return outward * (spring - turning - Tuning.Damping * outwardSpeed) + along * drive;
    }

    private Vector2 AnchorVelocity(int anchor) => Level.Anchors[anchor].VelocityAt(_clock * StepSeconds);

    /// <summary>Positive when the ball is moving counter-clockwise around the anchor.</summary>
    private float AngularSpeed(int anchor)
    {
        Vector2 offset = Position - AnchorPosition(anchor);
        Vector2 velocity = Velocity - AnchorVelocity(anchor);
        return offset.X * velocity.Y - offset.Y * velocity.X;
    }

    private void HitWalls()
    {
        for (int i = 0; i < Level.Walls.Count; i++)
        {
            if (_broken[i]) continue;

            Wall wall = Level.Walls[i];
            Vector2 half = wall.Size / 2;
            Vector2 offset = Position - wall.Center;
            Vector2 nearest = Vector2.Clamp(offset, -half, half);
            Vector2 gap = offset - nearest;
            float distance = gap.Length();
            if (distance >= BallRadius) continue;

            if (wall.Breakable && Burning && Velocity.Length() >= BreakSpeed)
            {
                _broken[i] = true;
                continue;
            }

            Vector2 normal;
            if (distance > 0.0001f)
            {
                normal = gap / distance;
                Position += normal * (BallRadius - distance);
            }
            else
            {
                // The centre is inside the wall: leave through the nearest side.
                Vector2 depth = half - Vector2.Abs(offset);
                normal = depth.X < depth.Y ? new Vector2(MathF.CopySign(1, offset.X), 0) : new Vector2(0, MathF.CopySign(1, offset.Y));
                Position += normal * (MathF.Min(depth.X, depth.Y) + BallRadius);
            }

            float into = Vector2.Dot(Velocity, normal);
            if (into >= 0f) continue;
            Velocity -= normal * into * (1f + Bounciness);
            Hits++;
            HitPosition = wall.Center + nearest;
            HitSpeed = -into;

            // A bounce can turn the ball around. Orbit the new way instead of grinding against the wall.
            if (Attached is { } anchor) _spin = AngularSpeed(anchor) < 0f ? -1f : 1f;
        }
    }

    private void UsePortals()
    {
        for (int i = 0; i < _arrivals.Length; i++)
        {
            Portal portal = Level.Portals[i];
            if (_arrivals[i] is { } arrival)
            {
                if (Vector2.Distance(arrival, Position) > PortalRadius) _arrivals[i] = null;
                continue;
            }

            bool atFirst = Vector2.Distance(portal.First, Position) <= PortalRadius;
            if (!atFirst && Vector2.Distance(portal.Second, Position) > PortalRadius) continue;
            (Vector2 from, Vector2 to) = atFirst ? (portal.First, portal.Second) : (portal.Second, portal.First);
            Position += to - from;
            _previousPosition = Position; // otherwise the drawn ball would streak across the level
            _arrivals[i] = to;
            Jumps++;
            _jumped = true;
            Release();
            return; // one jump per step, even if another portal starts right here
        }
    }

    private void Collect()
    {
        for (int i = 0; i < _coins.Length; i++)
        {
            if (_coins[i] || Vector2.Distance(Level.Coins[i], Position) > BallRadius + CoinRadius) continue;
            _coins[i] = true;
            CoinsCollected++;
        }

        for (int i = 0; i < _pickups.Length; i++)
        {
            if (_pickups[i] || Vector2.Distance(Level.NitroPickups[i], Position) > BallRadius + PickupRadius) continue;
            _pickups[i] = true;
            Nitro = MathF.Min(Nitro + NitroPerPickup, NitroCapacity);
        }
    }

    private bool TouchesHazard()
    {
        foreach (Hazard hazard in Level.Hazards)
            if (Vector2.Distance(hazard.PositionAt(_clock * StepSeconds), Position) < hazard.Radius + BallRadius) return true;
        return false;
    }
}
