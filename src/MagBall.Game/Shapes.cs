using System.Numerics;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>The solid things in a level. They are 1 unit large and get their real size when they are drawn.</summary>
public static class Shapes
{
    /// <summary>A sphere of dark steel with a glowing belt. The tips of the spikes are exactly 1 away from the centre.</summary>
    public static Mesh Mine()
    {
        const int spikes = 18;
        var mesh = new MeshBuilder();
        // Two halves with a gap between them, in which the light sits.
        foreach (int side in new[] { 1, -1 })
        {
            var shell = new List<(float, float)>();
            for (int i = 0; i <= 9; i++)
            {
                (float sin, float cos) = MathF.SinCos(MathF.PI * 0.46f * i / 9);
                shell.Add((i == 0 ? 0f : sin * 0.62f, cos * 0.62f));
            }
            shell.Add((0.54f, 0.05f));
            mesh.Lathe([.. shell], Vector3.Zero, Vector3.UnitZ * side, 32, round: true, shade: 0.55f);
        }
        mesh.Lathe([(0.55f, 0.08f), (0.55f, -0.08f)], Vector3.Zero, Vector3.UnitZ, 28, light: 1f);

        for (int i = 0; i < spikes; i++)
        {
            // Spread evenly by winding a spiral around the sphere.
            float y = 1f - 2f * (i + 0.5f) / spikes;
            (float sin, float cos) = MathF.SinCos(i * MathF.PI * (3f - MathF.Sqrt(5f)));
            var direction = new Vector3(new Vector2(cos, sin) * MathF.Sqrt(1f - y * y), y);
            mesh.Lathe([(0.13f, 0.65f), (0.18f, 0.62f), (0.18f, 0.5f)], Vector3.Zero, direction, 12, shade: 0.25f);
            mesh.Lathe([(0f, 1f), (0.05f, 0.87f)], Vector3.Zero, direction, 12, light: 1f);
            mesh.Lathe([(0.05f, 0.87f), (0.13f, 0.64f)], Vector3.Zero, direction, 12, round: true);
        }
        return mesh.Build();
    }

    /// <summary>A minted coin with a raised rim and a star on both sides. It stands upright and faces the camera.</summary>
    public static Mesh Coin()
    {
        var mesh = new MeshBuilder();
        foreach (int side in new[] { 1, -1 })
        {
            Vector3 axis = Vector3.UnitZ * side;
            mesh.Lathe([(0f, 0.09f), (0.76f, 0.09f), (0.8f, 0.17f), (0.94f, 0.17f), (1f, 0.11f), (1f, 0f)], Vector3.Zero, axis, 40);
            const float top = 0.17f, bottom = 0.09f;
            for (int i = 0; i < 10; i++)
            {
                Vector3 a = Corner(i), b = Corner(i + 1);
                // Rising to a point in the middle, so that every half of an arm catches the light differently.
                Vector3 peak = axis * (top + 0.06f), low = axis * bottom, high = axis * (bottom + 0.03f);
                Vector3 slope = Vector3.Normalize(Vector3.Cross(a - b, peak - a - high));
                if (slope.Z * side < 0) slope = -slope;
                mesh.Triangle(a + high, b + high, peak, slope, slope, slope);
                mesh.Quad(a + low, b + low, b + high, a + high, Vector3.Normalize(a + b));
            }
        }
        return mesh.Build();

        static Vector3 Corner(int i)
        {
            (float sin, float cos) = MathF.SinCos(i * MathF.PI / 5 + MathF.PI / 2);
            return new Vector3(cos, sin, 0) * (i % 2 == 0 ? 0.62f : 0.27f);
        }
    }

    /// <summary>A magnet: a shining core in a steel housing with coils around it. Fits in a sphere of radius 1.</summary>
    public static Mesh Magnet()
    {
        var mesh = new MeshBuilder();
        mesh.Lathe([(0f, 0.8f), (0.2f, 0.77f), (0.36f, 0.68f), (0.42f, 0.6f)], Vector3.Zero, Vector3.UnitZ, 32, round: true, light: 1f);
        mesh.Lathe([(0.42f, 0.56f), (0.47f, 0.68f), (0.58f, 0.66f), (0.63f, 0.54f)], Vector3.Zero, Vector3.UnitZ, 32);
        mesh.Lathe([(0.63f, 0.54f), (0.7f, 0.5f), (0.72f, 0.46f)], Vector3.Zero, Vector3.UnitZ, 32, shade: 0.35f);
        mesh.Lathe([(0.72f, 0.46f), (0.88f, 0.38f), (0.98f, 0.18f), (1f, 0f), (0.98f, -0.18f), (0.8f, -0.5f), (0f, -0.8f)], Vector3.Zero, Vector3.UnitZ, 32);
        for (int i = 0; i < 8; i++)
        {
            // The coils stick out a little, between the housing and its rim.
            (float sin, float cos) = MathF.SinCos((i + 0.5f) * MathF.Tau / 8);
            var outward = new Vector3(cos, sin, 0);
            var along = new Vector3(-sin, cos, 0);
            Vector3 inner = outward * 0.74f + Vector3.UnitZ * 0.52f, outer = outward * 0.95f + Vector3.UnitZ * 0.34f;
            Vector3 normal = Vector3.Normalize(outward * 0.65f + Vector3.UnitZ);
            mesh.Quad(inner - along * 0.09f, inner + along * 0.09f, outer + along * 0.12f, outer - along * 0.12f, normal, light: 0.55f);
        }
        return mesh.Build();
    }

    /// <summary>A star of arrows pointing outwards, so it can be told from a magnet without seeing the colour.</summary>
    public static Mesh Repeller()
    {
        var mesh = new MeshBuilder();
        mesh.Lathe([(0f, 0.62f), (0.2f, 0.58f), (0.32f, 0.48f)], Vector3.Zero, Vector3.UnitZ, 32, round: true, light: 1f);
        mesh.Lathe([(0.32f, 0.44f), (0.4f, 0.54f), (0.56f, 0.42f), (0.68f, 0.16f), (0.68f, -0.16f), (0.4f, -0.5f), (0f, -0.6f)], Vector3.Zero, Vector3.UnitZ, 32);
        for (int i = 0; i < 8; i++)
        {
            (float sin, float cos) = MathF.SinCos(i * MathF.Tau / 8);
            var direction = new Vector3(cos, sin, 0);
            mesh.Lathe([(0.1f, 1.45f), (0.1f, 1.05f)], Vector3.Zero, direction, 10, shade: 0.5f);
            mesh.Lathe([(0f, 2.1f), (0.26f, 1.5f)], Vector3.Zero, direction, 14, light: 0.5f);
            mesh.Lathe([(0.26f, 1.5f), (0.1f, 1.45f)], Vector3.Zero, direction, 14);
        }
        return mesh.Build();
    }

    /// <summary>A canister with a shining filling between two caps.</summary>
    public static Mesh Canister()
    {
        var mesh = new MeshBuilder();
        foreach (int side in new[] { 1, -1 })
        {
            Vector3 axis = Vector3.UnitY * side;
            mesh.Lathe([(0f, 1f), (0.24f, 1f), (0.28f, 0.95f), (0.28f, 0.84f), (0.58f, 0.78f), (0.7f, 0.68f), (0.7f, 0.5f), (0.62f, 0.44f), (0.5f, 0.44f)], Vector3.Zero, axis, 24);
            mesh.Lathe([(0.53f, 0.46f), (0.58f, 0.3f), (0.6f, 0f)], Vector3.Zero, axis, 24, round: true, light: 1f);
        }
        for (int i = 0; i < 3; i++)
        {
            (float sin, float cos) = MathF.SinCos(i * MathF.Tau / 3);
            mesh.Lathe([(0.07f, 0.5f), (0.07f, -0.5f)], new Vector3(cos, 0, sin) * 0.64f, Vector3.UnitY, 8);
        }
        return mesh.Build();
    }

    /// <summary>
    /// A block in its real size, because its slanted edges must be equally wide on every wall. The front edge shines.
    /// </summary>
    public static Mesh Block(Vector3 size)
    {
        const float edge = 0.09f;
        Vector3 half = size / 2;
        var mesh = new MeshBuilder();
        var inner = new Vector2(half.X - edge, half.Y - edge);
        Vector3 P(Vector2 corner, float z) => new(corner, z);
        Vector2[] outerCorners = [new(-half.X, -half.Y), new(half.X, -half.Y), new(half.X, half.Y), new(-half.X, half.Y)];
        Vector2[] innerCorners = [-inner, new(inner.X, -inner.Y), inner, new(-inner.X, inner.Y)];
        Vector3[] sides = [-Vector3.UnitY, Vector3.UnitX, Vector3.UnitY, -Vector3.UnitX];
        mesh.Quad(P(innerCorners[0], half.Z), P(innerCorners[1], half.Z), P(innerCorners[2], half.Z), P(innerCorners[3], half.Z), Vector3.UnitZ);
        for (int i = 0; i < 4; i++)
        {
            int next = (i + 1) % 4;
            mesh.Quad(P(innerCorners[i], half.Z), P(innerCorners[next], half.Z), P(outerCorners[next], half.Z - edge), P(outerCorners[i], half.Z - edge),
                Vector3.Normalize(sides[i] + Vector3.UnitZ), light: 1f);
            mesh.Quad(P(outerCorners[i], half.Z - edge), P(outerCorners[next], half.Z - edge), P(outerCorners[next], -half.Z), P(outerCorners[i], -half.Z), sides[i], shade: 0.8f);
        }
        return mesh.Build();
    }
}
