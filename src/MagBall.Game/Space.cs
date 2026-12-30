using System.Numerics;
using MagBall.Core;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>
/// The grid behind the play area, which makes the depth visible, and the fence around it. The grid is alive: gravity
/// wells pull it in, bursts send waves through it, and everything that shines lights it up.
/// </summary>
public sealed class Space
{
    private const float Depth = -4f;
    private const int Motes = 70;

    private const string GridShader = Lights.Inputs + """
        uniform vec4 wells[3];  // x, y, radius and pull
        uniform vec4 waves[4];  // x, y, seconds since the burst and strength
        uniform vec3 gridColor;
        uniform vec3 ball;      // z is how fast it is
        uniform float pixel;

        float line(vec2 p, float gap, float width)
        {
            vec2 near = (0.5 - abs(fract(p / gap) - 0.5)) * gap;
            vec2 on = 1.0 - smoothstep(width, width + pixel * 1.6, near);
            return max(on.x, on.y);
        }

        void main()
        {
            vec2 p = place.xy;
            float warmth = 0.0;
            for (int i = 0; i < 3; i++)
            {
                if (wells[i].z <= 0.0) break;
                vec2 away = place.xy - wells[i].xy;
                float far = length(away) / wells[i].z;
                // Lines near the centre come from further out, so the grid seems to sink into the well.
                p += away * 0.55 * exp(-far * far * 2.2);
                warmth += exp(-far * far * 3.0);
            }
            for (int i = 0; i < 4; i++)
            {
                if (waves[i].w <= 0.0) break;
                vec2 away = place.xy - waves[i].xy;
                float far = max(length(away), 0.001);
                float front = far - waves[i].z * 17.0;
                float swell = exp(-front * front * 0.35) * waves[i].w * exp(-waves[i].z * 2.2);
                p -= away / far * swell * 1.1;
                warmth += swell * 0.8;
            }
            vec2 pull = place.xy - ball.xy;
            p += pull * 0.16 * exp(-dot(pull, pull) * 0.16);

            float major = line(p, 3.0, 0.028), minor = line(p, 1.0, 0.004);
            vec2 knot = (fract(p / 3.0 + 0.5) - 0.5) * 3.0;
            float dots = 1.0 - smoothstep(0.07, 0.07 + pixel * 1.6, length(knot));

            vec3 light = gridColor * (0.50 + warmth * 0.8);
            vec3 haze = vec3(0.0);
            for (int i = 0; i < 8; i++)
            {
                if (float(i) >= lights) break;
                vec2 away = lightPlace[i].xy - place.xy;
                float fade = max(1.0 - length(away) / (lightPlace[i].w * 1.15), 0.0);
                light += lightColor[i] * fade * fade * 0.85;
                haze += lightColor[i] * fade * fade * fade * 0.055;
            }
            finalColor = vec4(light * (major * 0.75 + minor * 0.2 + dots * 0.9) + haze, 0.42); // and darkens the sky, so that it never competes with the level
        }
        """;

    private const string FenceShader = """
        uniform vec3 fenceColor;
        uniform vec3 danger;
        uniform vec3 ball;
        uniform float pixel;
        void main()
        {
            // uv.y is 1 at the front, where the ball flies, and -1 at the grid.
            float deep = (1.0 - uv.y) * 0.5;
            float edge = 1.0 - smoothstep(0.0, 1.0, deep / (0.012 + pixel * 0.35));
            float along = data.x > 0.5 ? place.y : place.x;
            float bars = smoothstep(0.42, 0.5, abs(fract(along) - 0.5));
            // Leaving the area loses the run, so the fence warns where the ball comes close.
            float near = exp(-dot(place.xy - ball.xy, place.xy - ball.xy) * 0.22);
            vec3 color = mix(fenceColor, danger, min(near * 1.4, 1.0));
            float veil = (0.07 + 0.10 * bars) * pow(1.0 - deep, 2.5) + near * (0.25 + 0.5 * bars) * (1.0 - deep);
            finalColor = vec4(color * (edge * (0.9 + near) + veil), 0.0);
        }
        """;

    private const string MoteShader = """
        void main()
        {
            float far = length(uv);
            finalColor = vec4(tint.rgb * tint.a * pow(max(1.0 - far, 0.0), 2.0), 0.0);
        }
        """;

    private readonly QuadBatch _grid = new(GridShader, 1), _fence = new(FenceShader, 4), _motes = new(MoteShader, Motes);
    private readonly (Vector3 Place, float Phase)[] _dust = CreateDust();

    /// <param name="waves">Up to four bursts: where, how many seconds ago and how strong.</param>
    /// <param name="pixel">The size of a screen pixel in the play area, for smooth edges.</param>
    public void Draw(World world, Theme theme, Lights lights, ReadOnlySpan<Vector4> waves, float time, float pixel)
    {
        Vector2 half = world.Level.HalfSize;
        var ball = new Vector3(world.DrawPosition, world.Velocity.Length());

        Span<Vector4> wells = stackalloc Vector4[3], bursts = stackalloc Vector4[4];
        for (int i = 0; i < Math.Min(3, world.Level.Wells.Count); i++)
            wells[i] = new Vector4(world.Level.Wells[i].Center, world.Level.Wells[i].Radius, world.Level.Wells[i].Strength);
        waves[..Math.Min(4, waves.Length)].CopyTo(bursts);
        Shader grid = _grid.Shader;
        lights.Apply(grid);
        Raylib.SetShaderValueV(grid, Raylib.GetShaderLocation(grid, "wells"), wells, ShaderUniformDataType.Vec4, 3);
        Raylib.SetShaderValueV(grid, Raylib.GetShaderLocation(grid, "waves"), bursts, ShaderUniformDataType.Vec4, 4);
        Shaders.Set(grid, "gridColor", Shaders.Rgb(theme.Grid));
        Shaders.Set(grid, "ball", ball);
        Shaders.Set(grid, "pixel", pixel * 1.15f); // it is further away than the play area
        _grid.Add(new Vector3(0, 0, Depth), new Vector3(half.X, 0, 0), new Vector3(0, half.Y, 0), Color.White);
        _grid.Draw(time);

        Shaders.Set(_fence.Shader, "fenceColor", Shaders.Rgb(theme.Border));
        Shaders.Set(_fence.Shader, "danger", Shaders.Rgb(Palette.Hazard));
        Shaders.Set(_fence.Shader, "ball", ball);
        Shaders.Set(_fence.Shader, "pixel", pixel);
        foreach (int side in new[] { -1, 1 })
        {
            _fence.Add(new Vector3(0, side * half.Y, Depth / 2), new Vector3(half.X, 0, 0), new Vector3(0, 0, -Depth / 2), Color.White);
            _fence.Add(new Vector3(side * half.X, 0, Depth / 2), new Vector3(0, half.Y, 0), new Vector3(0, 0, -Depth / 2), Color.White, new Vector3(1, 0, 0));
        }
        _fence.Draw(time);
        DrawDust(theme, half, time);
    }

    public void Unload()
    {
        foreach (QuadBatch batch in new[] { _grid, _fence, _motes }) batch.Unload();
    }

    /// <summary>Faint specks that drift between the grid and the play area. They are too small to be mistaken for anything.</summary>
    private void DrawDust(Theme theme, Vector2 half, float time)
    {
        foreach ((Vector3 place, float phase) in _dust)
        {
            float x = (place.X + time * 0.012f * (0.5f + phase)) % 1f * 2f - 1f;
            float y = place.Y + 0.02f * MathF.Sin(time * 0.3f + phase * 20f);
            float blink = 0.35f + 0.3f * MathF.Sin(time * (0.6f + phase) + phase * 40f);
            float fade = MathF.Min(1f, (1f - MathF.Abs(x)) * 8f); // no popping at the sides
            _motes.Add(new Vector3(x * half.X, y * half.Y, place.Z), 0.05f + 0.06f * phase, Raylib.Fade(theme.Trim, blink * fade));
        }
        _motes.Draw(time);
    }

    private static (Vector3, float)[] CreateDust()
    {
        var random = new Random(3);
        var dust = new (Vector3, float)[Motes];
        for (int i = 0; i < dust.Length; i++)
            dust[i] = (new Vector3(random.NextSingle(), random.NextSingle() * 1.9f - 0.95f, -3.6f + 2.8f * random.NextSingle()), random.NextSingle());
        return dust;
    }
}
