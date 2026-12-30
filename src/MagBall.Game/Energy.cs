using System.Numerics;
using MagBall.Core;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>
/// Everything made of light: the ball and its trail, beams, the fields of magnets, portals, wells and the exit. It is
/// drawn twice per frame, for the picture and for the glow, so drawing never changes anything here.
/// </summary>
public sealed class Energy
{
    private const float FlameLength = 2.5f, FlameWidth = 0.5f;

    // The camera looks up at the level a little. Round things have to lean the same way to look round.
    private static readonly Vector3 Lean = Vector3.Normalize(new Vector3(0, 26.4f, 8.8f));

    private readonly QuadBatch _wells = new(EnergyShaders.Well, 8);
    private readonly QuadBatch _exit = new(EnergyShaders.Exit, 1);
    private readonly QuadBatch _portals = new(EnergyShaders.Portal, 4);
    private readonly QuadBatch _fields = new(EnergyShaders.Fields, 64);
    private readonly QuadBatch _fire = new(EnergyShaders.Fire, 128);
    private readonly QuadBatch _beam = new(EnergyShaders.Beam, 1);
    private readonly QuadBatch _ball = new(EnergyShaders.Ball, 16);
    private readonly Trail _trail = new();

    private int _rows = 720;
    private bool _bright;

    private enum Field { RingLeft, RingRight, Idle, Lock, Waves, Reach, Track }

    /// <summary>Says which picture the next calls draw into, because raylib doesn't tell its size reliably.</summary>
    /// <param name="rows">Its height in pixels.</param>
    /// <param name="bright">It becomes the glow. That is added to the same thing in the scene, so it has to be darker.</param>
    public void Aim(int rows, bool bright) => (_rows, _bright) = (rows, bright);

    /// <summary>Remembers where the ball is. Call once per frame while the trail should grow.</summary>
    public void Record(World world) => _trail.Record(world);

    public void ClearTrail() => _trail.Clear();

    /// <summary>What lies behind mines, coins and magnets.</summary>
    /// <param name="target">The anchor a new click would grab. Null hides all marks.</param>
    public void DrawBehind(World world, int? target, float time)
    {
        Level level = world.Level;
        foreach (Well well in level.Wells)
            _wells.Add(At(well.Center, -0.15f), well.Radius * 1.12f, Palette.Well, new(well.Radius, well.Radius * 1.12f, 0));
        if (level.Exit is { } exit) _exit.Add(At(exit, -0.1f), World.ExitRadius * 1.6f, Palette.Exit, new(0, World.ExitRadius * 1.6f, 0));
        for (int i = 0; i < level.Portals.Count; i++)
        {
            float strength = world.IsResting(i) ? 0f : 1f;
            _portals.Add(At(level.Portals[i].First, -0.1f), 1.35f, Palette.Portals[i], new(3 + i, strength, 1.7f + i));
            _portals.Add(At(level.Portals[i].Second, -0.1f), 1.35f, Palette.Portals[i], new(3 + i, strength, 5.9f + i));
        }

        foreach (Hazard mine in level.Hazards) AddTrack(mine.Center, mine.Travel, Palette.Hazard);
        for (int i = 0; i < level.Anchors.Count; i++) AddAnchor(world, i, target);
        if (world.Attached is null && world.Status != Status.Won) AddReach(world, target);

        foreach (QuadBatch batch in new[] { _wells, _exit, _portals, _fields }) Draw(batch, level, time);
    }

    /// <summary>The ball with everything that belongs to it, and the ghost.</summary>
    public void DrawFront(World world, Ghost? ghost, float time)
    {
        Vector2 ball = world.DrawPosition;
        bool burning = world.Burning && world.Velocity != Vector2.Zero;
        float heading = world.Velocity == Vector2.Zero ? 0f : MathF.Atan2(world.Velocity.Y, world.Velocity.X);
        _trail.AddTo(_fire, world);
        if (burning)
        {
            Vector2 back = -Vector2.Normalize(world.Velocity);
            Vector2 middle = ball + back * (World.BallRadius * 0.5f + FlameLength / 2);
            _fire.Add(At(middle, -0.05f), At(back * FlameLength / 2, 0), At(new Vector2(-back.Y, back.X) * FlameWidth, 0),
                Palette.Nitro, new(1, FlameWidth, FlameLength / 2));
        }
        if (world.Attached is { } attached) AddBeam(world.DrawAnchorPosition(attached), ball, world.Level.Anchors[attached].Repels);

        // While the ball waits, the ghost would only cover it.
        if (ghost is not null && world.Status != Status.Ready) AddGhost(ghost, world.DrawSteps);
        if (world.Status != Status.Won) AddRound(ball, 0.05f, 0.95f, Palette.Ball, new(0, 0.95f, heading + (burning ? 10f : 0f)));

        foreach (QuadBatch batch in new[] { _fire, _beam, _ball }) Draw(batch, world.Level, time);
    }

    public void Unload()
    {
        foreach (QuadBatch batch in new[] { _wells, _exit, _portals, _fields, _fire, _beam, _ball }) batch.Unload();
    }

    private static Vector3 At(Vector2 point, float z) => new(point, z);

    private void Draw(QuadBatch batch, Level level, float time)
    {
        // 23 units fit into the height of a level of normal size. Larger levels are seen from further away.
        float zoom = MathF.Max(level.HalfSize.X / 15f, level.HalfSize.Y / 9f);
        Shaders.Set(batch.Shader, "pixel", 23f * zoom / _rows);
        Shaders.Set(batch.Shader, "gain", _bright ? 0.5f : 1f);
        batch.Draw(time);
    }

    private void AddField(Field kind, Vector2 center, float size, Color tint, float extra = 0f) =>
        _fields.Add(At(center, -0.05f), size, tint, new((float)kind, size, extra));

    private void AddAnchor(World world, int index, int? target)
    {
        Anchor anchor = world.Level.Anchors[index];
        Vector2 center = world.DrawAnchorPosition(index);
        bool held = index == world.Attached, active = held || (world.Attached is null && index == target);
        AddTrack(anchor.Center, anchor.Travel, anchor.Repels ? Palette.Repeller : Palette.Anchor);
        // Brackets on everything in reach, also while the ball hangs on another one, so the next grab can be planned.
        if (!held && target is not null && world.IsInRange(index))
            AddField(Field.Lock, center, 1.7f, anchor.Repels ? Palette.Repeller : Palette.Anchor, index == target ? 1f : 0f);
        if (anchor.Repels)
        {
            AddField(Field.Waves, center, active ? 3.6f : 2.6f, Palette.Repeller, active ? 1f : 0f);
            return;
        }
        if (!active)
        {
            AddField(Field.Idle, center, 2.6f, Raylib.Fade(Palette.Anchor, 0.45f));
            return;
        }

        Vector2 offset = world.DrawPosition - center;
        bool left = offset.X * world.Velocity.Y >= offset.Y * world.Velocity.X;
        // Before the grab the ring only shows where the ball would go, so it stays fainter.
        AddField(left ? Field.RingLeft : Field.RingRight, center, world.Tuning.OrbitRadius + 0.5f,
            Raylib.Fade(Palette.Anchor, held ? 1f : 0.55f), held ? MathF.Atan2(offset.Y, offset.X) : -10f);
    }

    private void AddReach(World world, int? target)
    {
        Vector2 ball = world.DrawPosition;
        float direction = -10f;
        Color tint = Palette.Border;
        if (target is { } index)
        {
            Vector2 offset = world.DrawAnchorPosition(index) - ball;
            direction = MathF.Atan2(offset.Y, offset.X);
            tint = world.Level.Anchors[index].Repels ? Palette.Repeller : Palette.Anchor;
        }
        AddField(Field.Reach, ball, world.Tuning.Range + 0.6f, tint, direction);
    }

    private void AddTrack(Vector2 center, Vector2 travel, Color color)
    {
        if (travel == Vector2.Zero) return;
        const float half = 0.3f; // of its thickness, which also has to fit the end stops
        Vector2 along = Vector2.Normalize(travel);
        float length = travel.Length() / 2 + half;
        _fields.Add(At(center + travel / 2, -0.1f), At(along * length, 0), At(new Vector2(-along.Y, along.X) * half, 0),
            Raylib.Fade(color, 0.6f), new((float)Field.Track, half, length));
    }

    private void AddBeam(Vector2 anchor, Vector2 ball, bool repels)
    {
        const float width = 0.6f;
        float length = Vector2.Distance(anchor, ball);
        if (length < 0.1f) return;
        Vector2 along = (ball - anchor) / length;
        _beam.Add(At((anchor + ball) / 2, 0f), At(along * length / 2, 0), At(new Vector2(-along.Y, along.X) * width, 0),
            repels ? Palette.Repeller : Palette.Anchor, new(repels ? 1 : 0, length, width));
    }

    private void AddRound(Vector2 center, float z, float size, Color tint, Vector3 data) =>
        _ball.Add(At(center, z), new Vector3(size, 0, 0), Lean * size, tint, data);

    /// <summary>A hologram with a dotted trail, unlike the solid ball of the player.</summary>
    private void AddGhost(Ghost ghost, float steps)
    {
        const int dots = 12, stepsApart = 5;
        Color color = Raylib.ColorLerp(Palette.Ball, Palette.Text, 0.55f);
        for (int i = _bright ? 0 : dots; i > 0; i--) // too small to matter in the glow
        {
            // Dots stay where they are, instead of sliding along with the ball.
            float then = (MathF.Floor(steps / stepsApart) - i + 1) * stepsApart;
            if (then < 0 || ghost.PositionAt(then) is not { } dot) continue;
            float strength = 1f - (steps - then) / (dots * stepsApart);
            AddRound(dot, 0f, 0.22f, Raylib.Fade(color, 0.8f * strength), new(2, 0.22f, 0));
        }
        if (ghost.PositionAt(steps) is { } ball) AddRound(ball, 0.02f, 0.6f, Raylib.Fade(color, 0.9f), new(1, 0.6f, 0));
    }
}
