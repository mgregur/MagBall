using System.Numerics;
using System.Runtime.InteropServices;

namespace MagBall.Core;

/// <summary>
/// The path of a run, to fly beside the player later. It holds positions and not the player's input, because replaying
/// input would only work if the browser and Windows did every calculation identically.
/// </summary>
public sealed class Ghost
{
    /// <summary>Simulation steps between two points, which makes 30 points per second.</summary>
    public const int StepsPerPoint = 4;

    // Two minutes. Someone who circles for ages must not fill up the browser's storage.
    private const int MaxPoints = 120 * 30;

    // Saved in place of an x to mark that the next point was reached by a jump. No level is that large.
    private const short JumpMark = short.MinValue;

    private readonly List<(Vector2 Position, bool Jumped)> _points = [];

    /// <param name="jumped">The ball didn't fly here from the previous point, so nothing may be drawn between them.</param>
    public void Add(Vector2 position, bool jumped = false)
    {
        if (_points.Count < MaxPoints) _points.Add((position, jumped));
    }

    /// <summary>Where the ball was this many steps into the run, or null once the run is over.</summary>
    public Vector2? PositionAt(float steps)
    {
        float at = MathF.Max(0f, steps) / StepsPerPoint;
        int index = (int)at;
        if (index >= _points.Count - 1) return null;

        (Vector2 from, _) = _points[index];
        (Vector2 to, bool jumped) = _points[index + 1];
        return jumped ? from : Vector2.Lerp(from, to, at - index);
    }

    /// <summary>Whole hundredths as 16-bit numbers: about 3 KB for a run of 20 seconds.</summary>
    public string ToText()
    {
        var numbers = new List<short>(_points.Count * 2);
        foreach ((Vector2 position, bool jumped) in _points)
        {
            if (jumped) numbers.AddRange([JumpMark, 0]);
            numbers.AddRange([(short)MathF.Round(position.X * 100), (short)MathF.Round(position.Y * 100)]);
        }
        return Convert.ToBase64String(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(numbers)));
    }

    /// <summary>Returns null for text that isn't a ghost. Losing one is no reason to stop the game.</summary>
    public static Ghost? FromText(string? text)
    {
        if (text is null) return null;
        var bytes = new byte[text.Length];
        if (!Convert.TryFromBase64String(text, bytes, out int length)) return null;

        ReadOnlySpan<short> numbers = MemoryMarshal.Cast<byte, short>(bytes.AsSpan(0, length));
        var ghost = new Ghost();
        bool jumped = false;
        for (int i = 0; i + 1 < numbers.Length; i += 2)
        {
            if (numbers[i] == JumpMark)
            {
                jumped = true;
                continue;
            }
            ghost.Add(new Vector2(numbers[i], numbers[i + 1]) / 100f, jumped);
            jumped = false;
        }
        return ghost;
    }
}
