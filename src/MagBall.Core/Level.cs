using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MagBall.Core;

/// <summary>Something to grab. It can travel to a second point and back forever, like a mine.</summary>
/// <param name="Travel">Offset from the centre to the far end. Zero for one that stays put.</param>
/// <param name="Period">Seconds for the way there and back.</param>
/// <param name="Repels">Pushes the ball straight away instead of letting it circle.</param>
public readonly record struct Anchor(Vector2 Center, Vector2 Travel = default, float Period = 1f, bool Repels = false)
{
    public bool Moves => Travel != Vector2.Zero;

    public Vector2 PositionAt(float seconds) => Drift.PositionAt(Center, Travel, Period, seconds);

    public Vector2 VelocityAt(float seconds) =>
        Moves ? Travel * (MathF.PI / Period * MathF.Sin(seconds / Period * MathF.Tau)) : Vector2.Zero;

    public static implicit operator Anchor(Vector2 center) => new(center);
}

/// <summary>The smooth way there and back that mines and anchors share.</summary>
internal static class Drift
{
    public static Vector2 PositionAt(Vector2 center, Vector2 travel, float period, float seconds) =>
        travel == Vector2.Zero ? center : center + travel * (0.5f - 0.5f * MathF.Cos(seconds / period * MathF.Tau));
}

/// <summary>A round area that pulls the ball towards its centre.</summary>
/// <param name="Strength">The pull halfway to the edge, where it is strongest.</param>
public readonly record struct Well(Vector2 Center, float Radius, float Strength)
{
    /// <summary>
    /// Nothing at the centre and at the edge. The pull depends only on the place, so a ball that coasts through leaves
    /// about as fast as it came in.
    /// </summary>
    public Vector2 PullAt(Vector2 position)
    {
        Vector2 inward = Center - position;
        float part = inward.Length() / Radius;
        if (part is >= 1f or < 0.0001f) return Vector2.Zero;
        return Vector2.Normalize(inward) * (Strength * 4f * part * (1f - part));
    }
}

/// <summary>Two circles that lead to each other.</summary>
public readonly record struct Portal(Vector2 First, Vector2 Second);

/// <param name="Breakable">Shatters when hit fast with nitro burning.</param>
public readonly record struct Wall(Vector2 Center, Vector2 Size, bool Breakable = false);

/// <summary>A mine. It can drift from its centre to a second point and back, forever.</summary>
/// <param name="Travel">Offset from the centre to the far end of the drift. Zero for a mine that stays put.</param>
/// <param name="Period">Seconds for the way there and back.</param>
public readonly record struct Hazard(Vector2 Center, float Radius, Vector2 Travel = default, float Period = 1f)
{
    public Vector2 PositionAt(float seconds) => Drift.PositionAt(Center, Travel, Period, seconds);
}

/// <param name="LaunchVelocity">Velocity the ball gets when the first anchor is grabbed.</param>
/// <param name="HalfSize">Half the width and height of the play area, centred on the origin.</param>
/// <param name="Anchors">Everything that can be grabbed, so also the repellers.</param>
public sealed record Level(Vector2 Start, Vector2 LaunchVelocity, Vector2 HalfSize, IReadOnlyList<Anchor> Anchors)
{
    public string Name { get; init; } = "";
    public string Hint { get; init; } = "";

    /// <summary>A bonus. The level can be finished without them.</summary>
    public IReadOnlyList<Vector2> Coins { get; init; } = [];

    public Vector2? Exit { get; init; }

    /// <summary>Positions of the pickups that refill the nitro tank.</summary>
    public IReadOnlyList<Vector2> NitroPickups { get; init; } = [];

    public IReadOnlyList<Wall> Walls { get; init; } = [];
    public IReadOnlyList<Hazard> Hazards { get; init; } = [];
    public IReadOnlyList<Well> Wells { get; init; } = [];
    public IReadOnlyList<Portal> Portals { get; init; } = [];

    /// <summary>Null while a level is being made and nobody knows yet how fast it can be finished.</summary>
    public Medals? Medals { get; init; }
}

/// <param name="Id">File name without extension. Saved progress refers to levels by this.</param>
public sealed record LevelEntry(string Id, Level Level)
{
    /// <summary>Changes whenever old times stop being comparable.</summary>
    public string Layout { get; } = Fingerprint.Of(Level, new Tuning());

    /// <summary>Counted from 1. It comes from the file name, which looks like "w2-05-ferry".</summary>
    public int World { get; } = Id is ['w', >= '1' and <= '9', '-', ..] ? Id[1] - '0' : 1;
}

/// <summary>Reads levels from JSON. The format is described in the README.</summary>
public static partial class LevelFile
{
    // The browser build removes unused code, so JSON can't look up types while the game runs.
    [JsonSourceGenerationOptions(
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
    [JsonSerializable(typeof(Data))]
    private sealed partial class LevelJson : JsonSerializerContext;

    private sealed class Data
    {
        public string? Name { get; set; }
        public string Hint { get; set; } = "";
        public float[] Size { get; set; } = [30, 18];
        public float[]? Start { get; set; }
        public float[] Launch { get; set; } = [0, 0];
        public float[]? Exit { get; set; }
        public float[][] Anchors { get; set; } = [];
        public float[][] Repellers { get; set; } = [];
        public float[][] Coins { get; set; } = [];
        public float[][] Nitro { get; set; } = [];
        public float[][] Walls { get; set; } = [];
        public float[][] Breakable { get; set; } = [];
        public float[][] Hazards { get; set; } = [];
        public float[][] Wells { get; set; } = [];
        public float[][] Portals { get; set; } = [];
        public float[]? Medals { get; set; }
    }

    /// <summary>Loads every level in a folder, in file name order.</summary>
    public static IReadOnlyList<LevelEntry> LoadFolder(string folder) =>
    [
        .. Directory.GetFiles(folder, "*.json")
            .Order(StringComparer.OrdinalIgnoreCase)
            .Select(path => new LevelEntry(Path.GetFileNameWithoutExtension(path), Load(path)))
    ];

    private static Level Load(string path)
    {
        try
        {
            return Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is JsonException or FormatException)
        {
            throw new FormatException($"Level file {Path.GetFileName(path)}: {e.Message}", e);
        }
    }

    public static Level Parse(string json)
    {
        Data data = JsonSerializer.Deserialize(json, LevelJson.Default.Data) ?? throw new FormatException("the file is empty.");
        if (data.Anchors.Length + data.Repellers.Length == 0)
            throw new FormatException("\"anchors\" or \"repellers\" needs at least one entry.");
        // The game only has two colours and symbols to tell pairs apart.
        if (data.Portals.Length > 2) throw new FormatException("\"portals\" can have two pairs at most.");

        return new Level(Point(data.Start, "start"), Point(data.Launch, "launch"), Point(data.Size, "size") / 2,
            [.. data.Anchors.Select(a => ToAnchor(a, "anchors", repels: false)), .. data.Repellers.Select(r => ToAnchor(r, "repellers", repels: true))])
        {
            Name = data.Name ?? throw new FormatException("\"name\" is missing."),
            Hint = data.Hint,
            Exit = Point(data.Exit, "exit"),
            Coins = Points(data.Coins, "coins"),
            NitroPickups = Points(data.Nitro, "nitro"),
            Walls =
            [
                .. data.Walls.Select(w => ToWall(w, "walls", breakable: false)),
                .. data.Breakable.Select(w => ToWall(w, "breakable", breakable: true)),
            ],
            Hazards = [.. data.Hazards.Select(ToHazard)],
            Wells = [.. data.Wells.Select(ToWell)],
            Portals = [.. data.Portals.Select(p => Numbers(p, 4, "portals")).Select(p => new Portal(new(p[0], p[1]), new(p[2], p[3])))],
            Medals = data.Medals is null ? null : ToMedals(data.Medals),
        };
    }

    private static Anchor ToAnchor(float[] value, string name, bool repels) => value switch
    {
        [var x, var y] => new Anchor(new(x, y), Repels: repels),
        [var x, var y, var toX, var toY, var period] when period > 0 => new Anchor(new(x, y), new Vector2(toX - x, toY - y), period, repels),
        _ => throw new FormatException($"\"{name}\" needs [x, y] or [x, y, toX, toY, seconds]."),
    };

    private static Well ToWell(float[] value)
    {
        Numbers(value, 4, "wells");
        if (value[2] <= 0) throw new FormatException("\"wells\" needs a radius above 0.");
        return new Well(new(value[0], value[1]), value[2], value[3]);
    }

    private static Hazard ToHazard(float[] value) => value switch
    {
        [var x, var y, var radius] => new Hazard(new(x, y), radius),
        [var x, var y, var radius, var toX, var toY, var period] when period > 0 =>
            new Hazard(new(x, y), radius, new Vector2(toX - x, toY - y), period),
        _ => throw new FormatException("\"hazards\" needs [x, y, radius] or [x, y, radius, toX, toY, seconds]."),
    };

    private static Medals ToMedals(float[] value)
    {
        int[] times = [.. Numbers(value, 3, "medals").Select(seconds => (int)MathF.Round(seconds * 100))];
        if (times[2] <= 0 || times[0] <= times[1] || times[1] <= times[2])
            throw new FormatException("\"medals\" needs [bronze, silver, gold], each shorter than the one before.");
        return new Medals(times[0], times[1], times[2]);
    }

    private static Wall ToWall(float[] value, string name, bool breakable)
    {
        Numbers(value, 4, name);
        return new Wall(new Vector2(value[0], value[1]), new Vector2(value[2], value[3]), breakable);
    }

    private static Vector2[] Points(float[][] values, string name) => [.. values.Select(v => Point(v, name))];

    private static Vector2 Point(float[]? value, string name)
    {
        float[] numbers = Numbers(value, 2, name);
        return new Vector2(numbers[0], numbers[1]);
    }

    private static float[] Numbers(float[]? value, int count, string name) =>
        value?.Length == count ? value : throw new FormatException($"\"{name}\" needs {count} numbers per entry.");
}
