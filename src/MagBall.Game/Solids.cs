using System.Numerics;
using MagBall.Core;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>Draws walls, glass, mines, magnets, coins and nitro: metal that reflects the sky and the lights of the level.</summary>
public sealed class Solids
{
    private const float AnchorRadius = 0.55f;
    private const float WallDepth = 1.4f;

    private static readonly Color Steel = new(126, 136, 158, 255);
    // Redder than the coin colour, because the blue light around it turns pure yellow into green.
    private static readonly Color Gold = new(255, 186, 48, 255);

    private const string Vertex = """
        attribute vec3 vertexPosition;
        attribute vec3 vertexNormal;
        attribute vec4 vertexColor;
        uniform mat4 mvp;
        uniform mat4 matModel;
        uniform mat4 matNormal;
        varying vec3 place;
        varying vec3 inside;
        varying vec3 normal;
        varying vec4 paint;
        void main()
        {
            place = (matModel * vec4(vertexPosition, 1.0)).xyz;
            inside = vertexPosition;
            normal = (matNormal * vec4(vertexNormal, 0.0)).xyz;
            paint = vertexColor;
            gl_Position = mvp * vec4(vertexPosition, 1.0);
        }
        """;

    private const string Fragment = Lights.Inputs + Shaders.Noise + """
        varying vec3 place;
        varying vec3 inside;
        varying vec3 normal;
        varying vec4 paint;
        uniform vec4 colDiffuse;
        uniform vec3 eye;
        uniform vec3 sunDirection;
        uniform vec3 sunColor;
        uniform vec3 skyA;
        uniform vec3 skyB;
        uniform vec3 shine;      // the light of the parts that shine by themselves
        uniform float metal;     // 0 for paint, 1 for polished metal
        uniform float pattern;   // 0 plain, 1 to 3 the plates of the walls in each world, 4 glass, 5 a coin
        uniform float lightOnly; // 1 while drawing what the bloom is made of
        uniform float time;

        // A made-up studio: a soft sky with two bright strips, which is what makes metal look like metal.
        vec3 mirror(vec3 r)
        {
            vec3 sky = mix(skyA * 0.35, skyB * 1.1, smoothstep(-0.6, 0.9, r.y));
            sky = mix(sky, vec3(dot(sky, vec3(0.33))), 0.65); // or gold would turn green under a green sky
            float strip = smoothstep(0.10, 0.0, abs(r.y - 0.42 - r.x * 0.25)) + 0.45 * smoothstep(0.05, 0.0, abs(r.y + 0.30 - r.x * 0.2));
            return sky + sunColor * strip * 0.8;
        }

        // Darker grooves between plates. Returns how deep a place is in one, and which plate it belongs to.
        vec2 groove(vec2 p, vec2 plate)
        {
            float row = floor(p.y / plate.y);
            p.x += plate.x * 0.5 * mod(row, 2.0);
            vec2 cell = floor(p / plate);
            vec2 edge = (0.5 - abs(fract(p / plate) - 0.5)) * plate;
            return vec2(1.0 - smoothstep(0.02, 0.055, min(edge.x, edge.y)), hash(cell + row * 3.1));
        }

        void main()
        {
            vec3 n = normalize(normal);
            vec3 toEye = normalize(eye - place);
            vec3 base = colDiffuse.rgb * paint.rgb;
            float polish = metal, own = paint.a, dark = 1.0;

            if (pattern > 0.5 && pattern < 3.5 && own < 0.5)
            {
                vec2 p = abs(n.z) > 0.5 ? place.xy : (abs(n.x) > 0.5 ? place.zy : place.xz);
                if (pattern < 1.5)
                {
                    // Hull plates of different sizes, some with vents, some with a row of small lit windows.
                    vec2 g = groove(p, vec2(2.4, 1.2));
                    vec2 q = fract(p / vec2(2.4, 1.2) + vec2(0.5 * mod(floor(p.y / 1.2), 2.0), 0.0));
                    vec2 small = groove(p, vec2(0.6, 0.3));
                    float split = step(0.62, g.y);
                    dark = (1.0 - 0.7 * g.x) * (0.62 + 0.30 * g.y) * (1.0 - 0.45 * small.x * split);
                    float vent = step(0.3, g.y) * step(g.y, 0.45) * step(0.2, q.x) * step(q.x, 0.5) * step(0.25, q.y) * step(q.y, 0.75);
                    dark *= 1.0 - 0.6 * vent * step(0.5, fract(q.y * 8.0));
                    float window = step(g.y, 0.16) * smoothstep(0.32, 0.36, q.y) * smoothstep(0.54, 0.50, q.y) * step(0.15, q.x) * step(q.x, 0.85) * step(0.35, fract(q.x * 9.0));
                    base += shine * window * 2.2;
                    polish += (g.y - 0.5) * 0.4;
                }
                else if (pattern < 2.5)
                {
                    // Copper windings: narrow ribs with a wide band now and then.
                    float rib = abs(fract(p.y * 2.2) - 0.5) * 2.0;
                    n = normalize(n + vec3(0.0, (fract(p.y * 2.2) - 0.5) * 0.9, 0.0));
                    float band = smoothstep(0.06, 0.03, abs(fract(p.x / 3.0) - 0.5) - 0.06);
                    dark = mix(0.55 + 0.45 * smoothstep(0.0, 0.35, 1.0 - rib), 0.75, band);
                    polish += 0.15 * (1.0 - band);
                }
                else
                {
                    // Dark crystal: large tilted facets.
                    vec2 q = mat2(0.8, 0.6, -0.6, 0.8) * p * 0.55;
                    vec2 cell = floor(q);
                    vec2 f = fract(q);
                    float half_ = step(f.x, f.y);
                    float id = hash(cell + half_ * 17.0);
                    n = normalize(n + vec3(id - 0.5, hash(cell + half_ * 5.0 + 3.0) - 0.5, 0.0) * 0.4);
                    vec2 rim2 = min(f, 1.0 - f);
                    float seam = min(min(rim2.x, rim2.y), abs(f.x - f.y) * 0.7);
                    dark = (0.38 + 0.26 * id) * (0.72 + 0.28 * smoothstep(0.0, 0.03, seam));
                    polish += 0.1;
                }
            }

            vec3 r = reflect(-toEye, n);
            float facing = max(dot(n, toEye), 0.0);
            float rim = pow(1.0 - facing, 3.0);
            float sun = max(dot(n, sunDirection), 0.0);
            float glint = pow(max(dot(r, sunDirection), 0.0), mix(14.0, 60.0, polish));

            vec3 lit = base * dark * (0.16 + skyB * 0.25 + sunColor * sun * mix(0.85, 0.5, polish));
            lit += mirror(r) * mix(vec3(0.12), base * 1.25, polish) * dark * mix(0.35, 1.0, polish);
            lit += sunColor * glint * mix(0.25, 0.75, polish) * dark;
            lit += (skyB * 0.5 + 0.12) * rim * 0.6;

            for (int i = 0; i < 8; i++)
            {
                if (float(i) >= lights) break;
                vec3 way = lightPlace[i].xyz - place;
                float far = length(way);
                float fade = max(1.0 - far / lightPlace[i].w, 0.0);
                way /= max(far, 0.001);
                float hit = max(dot(n, way) * 0.75 + 0.25, 0.0);
                float spark = pow(max(dot(r, way), 0.0), 24.0);
                lit += lightColor[i] * fade * fade * (base * hit * 1.3 + spark * 0.9 * (0.3 + polish)) * dark;
            }

            vec3 light = shine * own;
            float alpha = 1.0;
            if (pattern > 3.5 && pattern < 4.5)
            {
                // Glass: clear in the middle, bright towards the edges, with a gleam that wanders across.
                float sweep = place.x * 0.7 + place.y - time * 1.6;
                float gleam = smoothstep(0.75, 1.0, sin(sweep * 0.9)) * 0.35 + smoothstep(0.92, 1.0, sin(sweep * 0.9 + 0.7)) * 0.4;
                vec2 g = groove(place.xy * vec2(1.0, 1.0), vec2(0.9, 0.7));
                light += shine * (0.12 + gleam + g.x * 0.25 + rim * 0.5);
                lit = lit * 0.25 + light;
                alpha = clamp(0.24 + rim * 0.4 + gleam * 0.35 + own + g.x * 0.12, 0.0, 0.95);
                light *= 0.5;
            }
            else lit = mix(lit, shine * (0.75 + 0.5 * facing), min(own * 1.15, 1.0));
            if (pattern > 4.5) lit += shine; // a coin has to look golden under any light

            finalColor = mix(vec4(lit, alpha), vec4(light, 1.0), lightOnly);
        }
        """;

    private readonly Shader _shader = Shaders.Load(Vertex, Fragment);
    private readonly Mesh _mine = Shapes.Mine(), _coin = Shapes.Coin(), _magnet = Shapes.Magnet(), _repeller = Shapes.Repeller(), _canister = Shapes.Canister();
    private readonly List<Mesh> _blocks = []; // one per wall of the level below
    private Level? _level;
    private Material _material = Raylib.LoadMaterialDefault();
    private float _pattern;

    public Solids() => _material.Shader = _shader;

    /// <summary>Everything except the walls.</summary>
    /// <param name="bright">Only what shines, for the bloom. The rest is black, so that it still covers what is behind.</param>
    public void Draw(World world, int? target, int theme, Lights lights, Vector3 eye, float time, bool bright)
    {
        Prepare(theme, lights, eye, time, bright);
        Level level = world.Level;
        for (int i = 0; i < level.Anchors.Count; i++)
        {
            Anchor anchor = level.Anchors[i];
            bool held = i == world.Attached, active = held || i == target;
            Color strong = anchor.Repels ? Palette.Repeller : Palette.Anchor;
            Color color = active ? strong : anchor.Repels ? Palette.IdleRepeller : Palette.IdleAnchor;
            float pulse = held ? 1.05f + 0.12f * MathF.Sin(time * 14f) : active ? 0.85f : 0.4f;
            Put(anchor.Repels ? _repeller : _magnet, world.DrawAnchorPosition(i), AnchorRadius,
                Matrix4x4.CreateRotationZ(anchor.Repels ? 0f : time * (held ? 1.6f : 0.25f)), Raylib.ColorLerp(Steel, color, 0.4f), Shaders.Rgb(strong) * pulse, 0.8f);
        }

        for (int i = 0; i < level.Hazards.Count; i++)
        {
            // Bobbing only happens towards the camera, where it can't mislead about the position.
            var tumble = Matrix4x4.CreateFromYawPitchRoll(time * 0.5f + i, time * 0.35f + i * 2f, time * 0.2f);
            float beat = 1f + 0.35f * MathF.Sin(time * 4f + i * 1.7f);
            Put(_mine, world.DrawHazardPosition(i), level.Hazards[i].Radius, tumble, new Color(255, 52, 66, 255), Shaders.Rgb(new Color(255, 84, 62, 255)) * beat, 0.65f, 0.12f * MathF.Sin(time * 1.3f + i));
        }

        for (int i = 0; i < level.Coins.Count; i++)
        {
            if (world.IsCoinCollected(i)) continue;
            _pattern = 5;
            Put(_coin, level.Coins[i], World.CoinRadius, Matrix4x4.CreateRotationY(time * 2.4f + i * 0.7f), Gold, Shaders.Rgb(Gold) * 0.22f, 0.7f);
            _pattern = 0;
        }

        for (int i = 0; i < level.NitroPickups.Count; i++)
        {
            if (world.IsPickupCollected(i)) continue;
            Matrix4x4 tilt = Matrix4x4.CreateRotationY(time * 1.5f + i) * Matrix4x4.CreateRotationZ(0.35f + 0.1f * MathF.Sin(time * 1.7f + i));
            Put(_canister, level.NitroPickups[i], World.PickupRadius * 1.15f, tilt, Steel, Shaders.Rgb(Palette.Nitro) * (0.8f + 0.12f * MathF.Sin(time * 5f + i)), 0.8f);
        }
    }

    /// <summary>Call last, because glass must blend over everything behind it.</summary>
    public void DrawWalls(World world, int theme, Lights lights, Vector3 eye, float time, bool bright)
    {
        Level level = world.Level;
        if (_level != level) BuildWalls(level);
        Prepare(theme, lights, eye, time, bright);
        // Glass goes second so solid walls show through it.
        foreach (bool glass in new[] { false, true })
        {
            if (glass && bright) Raylib.BeginBlendMode(BlendMode.Additive);
            for (int i = 0; i < level.Walls.Count; i++)
            {
                if (level.Walls[i].Breakable != glass || world.IsBroken(i)) continue;
                _pattern = glass ? 4 : theme;
                Theme look = Theme.For(theme);
                Put(_blocks[i], level.Walls[i].Center, 1f, Matrix4x4.Identity, glass ? Palette.Nitro : look.Wall,
                    glass ? Shaders.Rgb(Palette.Nitro) : Shaders.Rgb(look.Trim) * (bright ? 0.35f : 0.85f), glass ? 0.4f : 0.45f, -0.3f);
            }
            if (glass && bright) Raylib.EndBlendMode();
        }
        _pattern = 0;
    }

    public void Unload()
    {
        foreach (Mesh mesh in _blocks.Concat([_mine, _coin, _magnet, _repeller, _canister])) Raylib.UnloadMesh(mesh);
        Raylib.UnloadMaterial(_material); // with its shader
    }

    private void BuildWalls(Level level)
    {
        foreach (Mesh block in _blocks) Raylib.UnloadMesh(block);
        _blocks.Clear();
        _blocks.AddRange(level.Walls.Select(w => Shapes.Block(new Vector3(w.Size, WallDepth))));
        _level = level;
    }

    private void Prepare(int theme, Lights lights, Vector3 eye, float time, bool bright)
    {
        Theme look = Theme.For(theme);
        lights.Apply(_shader);
        Shaders.Set(_shader, "eye", eye);
        Shaders.Set(_shader, "sunDirection", look.LightDirection);
        Shaders.Set(_shader, "sunColor", Shaders.Rgb(look.Light));
        Shaders.Set(_shader, "skyA", Shaders.Rgb(look.NebulaA));
        Shaders.Set(_shader, "skyB", Shaders.Rgb(look.NebulaB));
        Shaders.Set(_shader, "time", time);
        Shaders.Set(_shader, "lightOnly", bright ? 1f : 0f);
    }

    private unsafe void Put(Mesh mesh, Vector2 at, float size, Matrix4x4 turn, Color color, Vector3 shine, float metal, float z = 0f)
    {
        Shaders.Set(_shader, "shine", shine);
        Shaders.Set(_shader, "metal", metal);
        Shaders.Set(_shader, "pattern", _pattern);
        _material.Maps[(int)MaterialMapIndex.Albedo].Color = color;
        // Raylib keeps its matrices the other way around from .NET.
        Raylib.DrawMesh(mesh, _material, Matrix4x4.Transpose(turn * Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(new Vector3(at, z))));
    }
}
