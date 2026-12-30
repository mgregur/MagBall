using System.Numerics;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>
/// Collects triangles for a solid shape. Every corner has a shade, from dark to the full colour of the material, and
/// how much it shines by itself.
/// </summary>
public sealed class MeshBuilder
{
    private readonly List<Vector3> _positions = [], _normals = [];
    private readonly List<Color> _colors = [];

    /// <param name="shade">1 for the full colour of the material.</param>
    /// <param name="light">1 for a part that shines in the light colour of the material.</param>
    public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normalA, Vector3 normalB, Vector3 normalC, float shade = 1f, float light = 0f)
    {
        byte s = (byte)(255 * shade);
        var color = new Color(s, s, s, (byte)(255 * light));
        // Raylib leaves out triangles that turn away from the camera, so the corners have to go around the right way.
        bool swap = Vector3.Dot(Vector3.Cross(b - a, c - a), normalA + normalB + normalC) < 0;
        _positions.AddRange(swap ? [a, c, b] : [a, b, c]);
        _normals.AddRange(swap ? [normalA, normalC, normalB] : [normalA, normalB, normalC]);
        _colors.AddRange([color, color, color]);
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float shade = 1f, float light = 0f)
    {
        Triangle(a, b, c, normal, normal, normal, shade, light);
        Triangle(a, c, d, normal, normal, normal, shade, light);
    }

    /// <summary>Turns a line of points around an axis, like a vase on a potter's wheel.</summary>
    /// <param name="line">Distance from the axis and position along it, from one end to the other.</param>
    /// <param name="round">Smooth along the line, as on a sphere, instead of a clean edge at every point.</param>
    public void Lathe(ReadOnlySpan<(float Radius, float Along)> line, Vector3 origin, Vector3 axis, int sides, bool round = false, float shade = 1f, float light = 0f)
    {
        Vector3 right = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX));
        Vector3 up = Vector3.Cross(axis, right);
        var slopes = new Vector2[line.Length]; // the normal of the piece that starts at each point
        for (int i = 0; i + 1 < line.Length; i++)
            slopes[i] = Vector2.Normalize(new(line[i].Along - line[i + 1].Along, line[i + 1].Radius - line[i].Radius));
        slopes[^1] = slopes[^2];

        for (int i = 0; i + 1 < line.Length; i++)
        {
            Vector2 first = round && i > 0 ? Vector2.Normalize(slopes[i - 1] + slopes[i]) : slopes[i];
            Vector2 second = round ? Vector2.Normalize(slopes[i] + slopes[i + 1]) : slopes[i];
            (float Radius, float Along) from = line[i], to = line[i + 1];
            for (int side = 0; side < sides; side++)
            {
                Vector3 a = Around(side), b = Around(side + 1);
                Vector3 At(Vector3 around, (float Radius, float Along) point) => origin + around * point.Radius + axis * point.Along;
                Vector3 Normal(Vector3 around, Vector2 slope) => Vector3.Normalize(around * slope.X + axis * slope.Y);
                if (from.Radius > 0) Triangle(At(a, from), At(b, from), At(b, to), Normal(a, first), Normal(b, first), Normal(b, second), shade, light);
                if (to.Radius > 0) Triangle(At(a, from), At(b, to), At(a, to), Normal(a, first), Normal(b, second), Normal(a, second), shade, light);
            }
        }

        Vector3 Around(int side)
        {
            (float sin, float cos) = MathF.SinCos(side * MathF.Tau / sides);
            return right * cos + up * sin;
        }
    }

    public void Sphere(Vector3 center, float radius, int rings = 20, int sides = 32, float shade = 1f, float light = 0f)
    {
        var line = new (float, float)[rings + 1];
        for (int i = 0; i <= rings; i++)
        {
            (float sin, float cos) = MathF.SinCos(MathF.PI * i / rings);
            line[i] = (i is 0 || i == rings ? 0f : sin * radius, -cos * radius);
        }
        // From the bottom up, so that the normals point outwards.
        Array.Reverse(line);
        Lathe(line, center, Vector3.UnitZ, sides, round: true, shade, light);
    }

    public Mesh Build()
    {
        var mesh = new Mesh(_positions.Count, _positions.Count / 3);
        mesh.AllocVertices();
        mesh.AllocNormals();
        mesh.AllocColors();
        _positions.CopyTo(mesh.VerticesAs<Vector3>());
        _normals.CopyTo(mesh.NormalsAs<Vector3>());
        _colors.CopyTo(mesh.ColorsAs<Color>());
        Raylib.UploadMesh(ref mesh, false);
        return mesh;
    }
}
