using System.Numerics;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>
/// The glass boxes, coins and medals of the menus. One shader draws them all from a formula per shape, which keeps their
/// edges sharp at every size. What makes one shape different from the next travels with its corners instead of in
/// shader settings, so a whole screen of them is a single draw call.
/// </summary>
public sealed class UiShapes
{
    private enum Kind { Glass, Filled, Solid, Ring, Coin, Medal, Dim, Gauge, Light, Switch, Plate, Rays, Flash }

    private const string Vertex = """
        attribute vec3 vertexPosition;
        attribute vec2 vertexTexCoord;
        attribute vec3 vertexNormal;
        attribute vec4 vertexColor;
        uniform mat4 mvp;
        varying vec2 at;
        varying vec4 box;  // half the width and height, the corner radius and the amount
        varying float kind;
        varying vec4 tint;
        void main()
        {
            at = vertexTexCoord;
            kind = floor(vertexNormal.z / 65536.0);
            float rest = vertexNormal.z - kind * 65536.0;
            float radius = floor(rest / 256.0);
            // In quarter units, or as round as possible.
            box = vec4(vertexNormal.xy, radius > 254.5 ? min(vertexNormal.x, vertexNormal.y) : radius * 0.25, (rest - radius * 256.0) / 255.0);
            tint = vertexColor;
            gl_Position = mvp * vec4(vertexPosition, 1.0);
        }
        """;

    // The result is added to what is there after darkening that by the alpha, so one shape can cover and glow at once.
    private const string Fragment = """
        varying vec2 at;
        varying vec4 box;
        varying float kind;
        varying vec4 tint;
        uniform float pixel; // the size of a screen pixel
        uniform float time;

        float square(float x) { return x * x; }
        float roundBox(vec2 p, vec2 size, float radius)
        {
            vec2 q = abs(p) - size + radius;
            return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;
        }
        float hexagon(vec2 p, float radius)
        {
            p = abs(p);
            return max(p.y, p.x * 0.866 + p.y * 0.5) - radius * 0.866;
        }
        float inside(float d) { return clamp(0.5 - d / pixel, 0.0, 1.0); }
        float line(float d, float width) { return clamp(0.5 + (width * 0.5 - abs(d)) / pixel, 0.0, 1.0); }
        // A light that wanders over shiny things every few seconds. The place keeps neighbours out of step.
        float sweep(vec2 p, float size)
        {
            float phase = fract(time * 0.28 + dot(gl_FragCoord.xy - p / pixel, vec2(0.0007, 0.0005)));
            return exp(-square((p.x * 0.8 + p.y * 0.5) / size - phase * 9.0 + 2.5) * 9.0);
        }

        vec4 glass(float d, float down)
        {
            vec3 base = mix(vec3(0.085, 0.11, 0.215), vec3(0.03, 0.04, 0.095), down) + tint.rgb * (0.05 + 0.13 * box.w);
            // Bright at the top left corner and again faintly at the opposite one, like the edge of a thick pane.
            float corner = dot(at / box.xy, vec2(0.35, 0.65));
            float edge = 0.3 + 0.7 * smoothstep(0.1, -1.0, corner) + 0.3 * smoothstep(0.4, 1.0, corner);
            float sheen = smoothstep(0.35, 0.0, abs(at.x / box.x + at.y / box.y * 0.5 + 0.55)) * (1.0 - down) * 0.05;
            vec3 color = (base + sheen + tint.rgb * exp(d / 9.0) * 0.16) * 0.84 * inside(d);
            color += tint.rgb * line(d + 0.8, 1.5) * edge * (0.75 + 0.6 * box.w);
            color += tint.rgb * exp(-max(d, 0.0) / 8.0) * (1.0 - inside(d)) * (0.1 + 0.42 * box.w);
            return vec4(color, 0.84 * inside(d));
        }
        vec4 filled(float d, float down)
        {
            vec3 color = mix(tint.rgb * 0.98 + 0.05, tint.rgb * vec3(0.5, 0.62, 0.82), smoothstep(0.0, 1.0, down)) + 0.12 * box.w;
            color += line(d + 1.0, 1.6) * (0.55 - 0.4 * down) + exp(-square(at.x / box.x) * 3.0) * (1.0 - down) * 0.1;
            color += sweep(at, box.x * 0.7) * 0.22;
            vec3 glow = tint.rgb * exp(-max(d, 0.0) / 9.0) * (1.0 - inside(d)) * (0.32 + 0.35 * box.w);
            return vec4(color * inside(d) + glow, inside(d));
        }
        vec4 coin()
        {
            float radius = box.x, far = length(at) / radius;
            float side = dot(at, vec2(-0.55, -0.8)) / radius; // the light comes from the top left
            float rim = smoothstep(0.7, 0.76, far);
            vec3 color = tint.rgb * mix(0.78 + 0.3 * side, 0.92 + 0.5 * side, rim);
            color *= 1.0 - 0.35 * exp(-square((far - 0.72) / 0.05));
            color += smoothstep(0.42, 0.34, abs(at.x / radius) + abs(at.y / radius)) * vec3(0.28, 0.24, 0.1);
            color += sweep(at, radius) * vec3(0.7, 0.68, 0.5);
            float d = length(at) - radius;
            vec3 glow = tint.rgb * exp(-max(d, 0.0) / radius * 3.5) * 0.3 * (1.0 - inside(d));
            return vec4(color * inside(d) + glow, inside(d));
        }
        vec4 medal()
        {
            float radius = box.x, d = hexagon(at, radius), inner = hexagon(at, radius * 0.74);
            float side = floor(mod(atan(at.y, at.x) / 1.0472 + 6.0, 6.0));
            // Each of the six slanted edges catches the light differently.
            float facet = 0.5 + 0.5 * dot(vec2(cos((side + 0.5) * 1.0472), sin((side + 0.5) * 1.0472)), vec2(-0.5, -0.86));
            float shine = sweep(at, radius);
            vec3 color;
            if (box.w > 0.9) color = tint.rgb * mix(0.82 - 0.22 * at.y / radius, 0.5 + 0.85 * facet, inside(-inner)) + shine * 0.55;
            else color = mix(vec3(0.03, 0.04, 0.09), tint.rgb * 0.75, line(d + radius * 0.08, radius * 0.13));
            float cover = inside(d) * (box.w > 0.1 ? 1.0 : 0.75);
            vec3 glow = tint.rgb * exp(-max(d, 0.0) / radius * 3.2) * 0.42 * box.w * (1.0 - inside(d));
            return vec4(color * cover + glow, cover);
        }
        // Three parts, one per pickup, each made of slanted cells.
        vec4 gauge(float d)
        {
            float x = (at.x + at.y * 0.45) / box.x * 0.5 + 0.5;
            float cell = 1.0 / 24.0, inCell = abs(fract(x / cell) - 0.5) * 2.0;
            float third = abs(fract(x * 3.0 + 0.5) - 0.5) / 3.0 * box.x * 2.0;
            float on = step((floor(x / cell) + 0.5) * cell, box.w);
            float shape = inside(d) * smoothstep(1.0, 0.72, inCell) * smoothstep(1.2, 2.4, third);
            float tip = exp(-square((x - box.w) * 14.0)) * step(0.01, box.w);
            vec3 lit = tint.rgb * (0.85 + 0.35 * (0.5 - at.y / box.y * 0.5)) + tip * 0.35;
            vec3 color = mix(vec3(0.10, 0.13, 0.24), lit, on) * shape;
            float near = smoothstep(box.w + 0.04, box.w - 0.04, x) * smoothstep(-0.03, 0.02, x) * step(0.01, box.w);
            color += tint.rgb * exp(-max(d, 0.0) / 6.0) * smoothstep(16.0, 3.0, d) * near * 0.3 * (1.0 - shape);
            return vec4(color, shape * 0.9);
        }
        vec4 toggle(float d)
        {
            float knob = length(at - vec2((box.w * 2.0 - 1.0) * (box.x - box.y), 0.0)) - box.y * 0.68;
            vec3 track = mix(vec3(0.07, 0.09, 0.17), tint.rgb * 0.75, box.w);
            vec3 color = track * inside(d) + line(d + 0.8, 1.4) * mix(vec3(0.3, 0.36, 0.55), tint.rgb, box.w);
            color += tint.rgb * exp(-max(d, 0.0) / 6.0) * smoothstep(16.0, 3.0, d) * 0.4 * box.w * (1.0 - inside(d));
            color = mix(color, vec3(0.92, 0.95, 1.0) * (0.92 - 0.12 * at.y / box.y), inside(knob));
            return vec4(color, inside(d));
        }

        void main()
        {
            float d = roundBox(at, box.xy, box.z), down = at.y / box.y * 0.5 + 0.5;
            vec4 color;
            if (kind < 0.5) color = glass(d, down);
            else if (kind < 1.5) color = filled(d, down);
            else if (kind < 2.5) color = vec4(tint.rgb * inside(d) + tint.rgb * exp(-max(d, 0.0) / 5.0) * box.w * (1.0 - inside(d)), inside(d));
            else if (kind < 3.5)
            {
                float ring = line(length(at) - box.x * (1.0 - box.w * 0.5), box.x * box.w);
                color = vec4(tint.rgb * (ring + exp(-abs(length(at) - box.x) / box.x * 6.0) * 0.18), ring);
            }
            else if (kind < 4.5) color = coin();
            else if (kind < 5.5) color = medal();
            else if (kind < 6.5)
            {
                // A little noise, or the slow change from light to dark would show as rings.
                float grain = fract(sin(dot(gl_FragCoord.xy, vec2(12.9898, 78.233))) * 43758.5453) - 0.5;
                color = vec4(tint.rgb, 1.0) * clamp(box.w * (0.82 + 0.3 * dot(at / box.xy, at / box.xy)) + grain * 0.03, 0.0, 1.0);
            }
            else if (kind < 7.5) color = gauge(d);
            else if (kind < 8.5) color = vec4(tint.rgb * box.w * pow(max(0.0, 1.0 - length(at / box.xy)), 2.0), 0.0);
            else if (kind < 9.5) color = toggle(d);
            else if (kind < 10.5)
            {
                vec2 off = at / box.xy;
                off *= off;
                color = vec4(tint.rgb, 1.0) * box.w * smoothstep(1.0, 0.25, dot(off, off)); // between a box and an ellipse
            }
            else if (kind < 11.5)
            {
                float far = length(at) / box.x, angle = atan(at.y, at.x);
                float rays = pow(0.5 + 0.5 * sin(angle * 9.0 + time * 0.5), 3.0) + pow(0.5 + 0.5 * sin(angle * 7.0 - time * 0.35), 4.0);
                color = vec4(tint.rgb * box.w * (0.25 + rays * 0.6) * pow(max(0.0, 1.0 - far), 1.6), 0.0);
            }
            else color = vec4(tint.rgb, 1.0) * box.w * (0.3 + 0.9 * dot(at / box.xy, at / box.xy));
            finalColor = color * tint.a;
        }
        """;

    private readonly Shader _shader = Shaders.Load(Vertex, Fragment);
    private float _time;

    /// <summary>Applied to everything, for screens that fade in and slide into place.</summary>
    public float Opacity { get; set; } = 1f;
    public float Shift { get; set; }

    /// <summary>From here on only shapes can be drawn, until <see cref="End"/>.</summary>
    public void Begin(float scale, float seconds)
    {
        _time = (_time + seconds) % 1000f; // small numbers, so that the browser's shaders stay precise
        Shaders.Set(_shader, "pixel", 1f / scale);
        Shaders.Set(_shader, "time", _time);
        Resume();
    }

    public void Resume()
    {
        Raylib.BeginBlendMode(BlendMode.AlphaPremultiply);
        Raylib.BeginShaderMode(_shader);
    }

    public void End()
    {
        Raylib.EndShaderMode();
        Raylib.EndBlendMode();
    }

    /// <param name="glow">From 0 to 1.</param>
    public void Glass(Rectangle area, Color edge, float glow, float radius = 12) => Box(Kind.Glass, area, edge, radius, glow, 34);
    public void Filled(Rectangle area, Color color, float glow, float radius = 12) => Box(Kind.Filled, area, color, radius, glow, 40);
    public void Solid(Rectangle area, Color color, float radius = 0, float glow = 0) => Box(Kind.Solid, area, color, radius, glow, glow > 0 ? 20 : 1);
    public void Dot(Vector2 center, float radius, Color color, float glow = 0) => Solid(Around(center, radius), color, radius, glow);

    /// <param name="thickness">Part of the radius.</param>
    public void Ring(Vector2 center, float radius, Color color, float thickness) => Box(Kind.Ring, Around(center, radius), color, 0, thickness, radius * 0.6f);
    public void Coin(Vector2 center, float radius, Color color) => Box(Kind.Coin, Around(center, radius), color, 0, 1, radius);

    /// <param name="solid">Otherwise only the outline is drawn.</param>
    public void Medal(Vector2 center, float radius, Color color, bool solid) => Box(Kind.Medal, Around(center, radius), color, 0, solid ? 1 : 0, radius);

    /// <summary>Darkens an area, the corners a bit more than the middle.</summary>
    public void Dim(Rectangle area, Color color, float amount) => Box(Kind.Dim, area, color, 0, amount, 0);
    public void Gauge(Rectangle area, Color color, float filled) => Box(Kind.Gauge, area, color, 3, filled, 16);
    public void Light(Vector2 center, Vector2 size, Color color, float strength) =>
        Box(Kind.Light, new Rectangle(center - size, size * 2), color, 0, strength, 0);
    /// <summary>Colours the edges of an area more than its middle, where the player is looking.</summary>
    public void Flash(Rectangle area, Color color, float amount) => Box(Kind.Flash, area, color, 0, amount, 0);

    /// <summary>Slowly turning beams, behind something to be proud of.</summary>
    public void Rays(Vector2 center, float radius, Color color, float strength) => Box(Kind.Rays, Around(center, radius), color, 0, strength, 0);
    public void Switch(Rectangle area, Color color, float on) => Box(Kind.Switch, area, color, area.Height / 2, on, 16);

    /// <summary>A shadow without an edge, to keep text readable on top of the level.</summary>
    public void Plate(Rectangle area, float amount) => Box(Kind.Plate, area, Palette.Background, 0, amount, 0);

    public void Unload() => Raylib.UnloadShader(_shader);

    private static Rectangle Around(Vector2 center, float radius) => new(center.X - radius, center.Y - radius, radius * 2, radius * 2);

    private void Box(Kind kind, Rectangle area, Color color, float radius, float amount, float margin)
    {
        float halfWidth = area.Width / 2, halfHeight = area.Height / 2;
        if (halfWidth <= 0 || halfHeight <= 0 || Opacity <= 0) return;
        float x = area.X + halfWidth, y = area.Y + halfHeight + Shift;
        float right = halfWidth + margin, bottom = halfHeight + margin;
        radius = radius >= MathF.Min(halfWidth, halfHeight) ? 255 : MathF.Min(254, MathF.Round(radius * 4));
        float packed = (int)kind * 65536f + radius * 256f + MathF.Round(Math.Clamp(amount, 0f, 1f) * 255f);

        Rlgl.CheckRenderBatchLimit(4);
        Rlgl.Begin(DrawMode.Quads);
        Rlgl.Color4ub(color.R, color.G, color.B, (byte)(color.A * Opacity));
        Rlgl.Normal3f(halfWidth, halfHeight, packed);
        Corner(-right, -bottom);
        Corner(-right, bottom);
        Corner(right, bottom);
        Corner(right, -bottom);
        Rlgl.End();

        void Corner(float dx, float dy)
        {
            Rlgl.TexCoord2f(dx, dy);
            Rlgl.Vertex2f(x + dx, y + dy);
        }
    }
}
