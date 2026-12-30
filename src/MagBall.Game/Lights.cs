using System.Numerics;
using MagBall.Core;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>Everything that throws light on its surroundings: the ball, the magnet that holds it, the exit and so on.</summary>
public sealed class Lights
{
    public const int Limit = 8;

    private readonly Vector4[] _places = new Vector4[Limit]; // x, y, z and how far the light reaches
    private readonly Vector3[] _colors = new Vector3[Limit];
    private int _count;

    /// <summary>Collects this frame's lights. The most important ones come first, because there is a limit.</summary>
    /// <param name="flash">A short light where something just burst.</param>
    public void Collect(World world, int? target, (Vector2 Center, Color Color, float Strength) flash, float time, int limit)
    {
        _count = 0;
        Vector2 ball = world.DrawPosition;
        if (world.Status != Status.Won) Add(ball, world.Burning ? Palette.Nitro : Palette.Ball, 7f, world.Burning ? 1.7f : 1.2f);
        if (flash.Strength > 0.01f) Add(flash.Center, flash.Color, 11f, flash.Strength * 2f);
        if (world.Level.Exit is { } exit) Add(exit, Palette.Exit, 6.5f, 1.1f + 0.15f * MathF.Sin(time * 2f));
        if ((world.Attached ?? target) is { } anchor)
            Add(world.DrawAnchorPosition(anchor), world.Level.Anchors[anchor].Repels ? Palette.Repeller : Palette.Anchor, 6f, world.Attached is null ? 0.6f : 1.1f);
        for (int i = 0; i < world.Level.Portals.Count; i++)
        {
            Add(world.Level.Portals[i].First, Palette.Portals[i], 4.5f, 0.7f);
            Add(world.Level.Portals[i].Second, Palette.Portals[i], 4.5f, 0.7f);
        }
        for (int i = 0; i < world.Level.NitroPickups.Count; i++)
            if (!world.IsPickupCollected(i)) Add(world.Level.NitroPickups[i], Palette.Nitro, 3.5f, 0.6f);
        for (int i = 0; i < world.Level.Hazards.Count; i++) Add(world.DrawHazardPosition(i), Palette.Hazard, world.Level.Hazards[i].Radius + 3f, 0.55f);

        void Add(Vector2 place, Color color, float reach, float strength)
        {
            if (_count >= Math.Min(limit, Limit)) return;
            _places[_count] = new Vector4(place, 0.5f, reach);
            _colors[_count++] = Shaders.Rgb(color) * strength;
        }
    }

    /// <summary>Hands them to a shader that contains <see cref="Inputs"/>.</summary>
    public void Apply(Shader shader)
    {
        Shaders.Set(shader, "lights", (float)_count);
        Raylib.SetShaderValueV(shader, Raylib.GetShaderLocation(shader, "lightPlace"), _places, ShaderUniformDataType.Vec4, Limit);
        Raylib.SetShaderValueV(shader, Raylib.GetShaderLocation(shader, "lightColor"), _colors, ShaderUniformDataType.Vec3, Limit);
    }

    public const string Inputs = """
        uniform float lights;
        uniform vec4 lightPlace[8];
        uniform vec3 lightColor[8];

        """;
}
