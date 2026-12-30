using System.Numerics;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>Sparks, shards, shock waves and screen shake. They only decorate: nothing here can change how a run goes.</summary>
public sealed class Effects
{
    private enum Kind { Spark, Shard, Puff, Ring }

    private struct Particle
    {
        public Kind Kind;
        public Vector3 Position, Velocity;
        public float Age, Life, Size, Turn;
        public Color Color;
    }

    private const float ShakeSeconds = 0.35f, WaveSeconds = 1.6f, FlashSeconds = 0.45f;

    private const string Fragment = Shaders.Noise + """
        void main()
        {
            // data is the kind, how much of its life is left, and a number that differs per particle.
            float left = data.y;
            float far = length(uv);
            vec3 light;
            float cover = 0.0;
            if (data.x < 0.5)
            {
                // A streak with a white-hot head.
                float across = exp(-uv.y * uv.y * 7.0);
                float along = smoothstep(-1.0, 0.75, uv.x) * (1.0 - smoothstep(0.75, 1.0, uv.x));
                float heat = across * along * min(left * 2.0, 1.0);
                light = tint.rgb * heat * 1.35 + vec3(pow(heat, 5.0)) * 0.4;
            }
            else if (data.x < 1.5)
            {
                // A splinter: a triangle that flashes as it tumbles.
                float side = min(uv.y + 0.8, min(0.75 - uv.y * 0.55 - uv.x * 1.35, 0.75 - uv.y * 0.55 + uv.x * 1.35));
                float shape = smoothstep(0.0, 0.12, side);
                float edge = shape * (1.0 - smoothstep(0.05, 0.35, side));
                float flash = 0.35 + 0.65 * pow(abs(sin(time * 9.0 + data.z * 40.0)), 3.0);
                light = (tint.rgb * (0.35 + edge * 0.8) + vec3(0.8 * flash * edge)) * shape * min(left * 3.0, 1.0) * flash;
                cover = shape * 0.25 * left;
            }
            else if (data.x < 2.5)
            {
                // A wisp of hot gas that thins out.
                float body = max(1.0 - far, 0.0);
                float wisps = noise(uv * 2.5 + data.z * 50.0 + time * 0.6) * noise(uv * 5.0 - data.z * 30.0);
                light = tint.rgb * body * body * wisps * left * left * 2.2;
            }
            else
            {
                float width = 0.022 + 0.05 * left;
                float ring = exp(-pow((far - 0.86) / width, 2.0)) + 0.25 * smoothstep(0.2, 0.86, far) * (1.0 - smoothstep(0.86, 0.9, far));
                light = tint.rgb * ring * left * left;
            }
            finalColor = vec4(light * tint.a, cover);
        }
        """;

    private readonly Particle[] _particles = new Particle[900]; // when it is full, the oldest ones make room
    private readonly List<(Vector2 Center, float Age, float Strength)> _waves = [];
    private readonly QuadBatch _batch = new(Fragment, 900);
    private readonly Random _random = new();
    private int _next;
    private float _shake, _shakeAge = ShakeSeconds;
    private (Vector2 Center, Color Color, float Strength, float Age) _flash;

    public bool ShakeEnabled { get; set; } = true;

    /// <summary>Throws sparks in all directions.</summary>
    /// <param name="drift">Added to every spark, to make them fly on with the ball.</param>
    public void Burst(Vector2 center, int count, float speed, Color color, float size = 0.1f, float life = 0.45f, Vector2 drift = default) =>
        Throw(Kind.Spark, center, count, speed, color, size * 0.75f, life * 1.25f, drift);

    /// <summary>Splinters of glass.</summary>
    public void Shatter(Vector2 center, int count, float speed, Color color, float size, float life, Vector2 drift = default) =>
        Throw(Kind.Shard, center, count, speed, color, size, life, drift);

    /// <summary>Glowing gas that stays behind for a moment.</summary>
    public void Puff(Vector2 center, int count, float speed, Color color, float size, float life, Vector2 drift = default) =>
        Throw(Kind.Puff, center, count, speed, color, size, life, drift);

    /// <summary>A ring that runs outwards and lights up its surroundings.</summary>
    public void Ring(Vector2 center, float radius, Color color, float life = 0.5f)
    {
        Put(new Particle { Kind = Kind.Ring, Position = new Vector3(center, -0.35f), Life = life, Size = radius, Color = color });
        _flash = (center, color, MathF.Min(1f, radius / 4f), 0f);
    }

    /// <summary>Sends a wave through the grid.</summary>
    /// <param name="strength">From 0 to 1.</param>
    public void Wave(Vector2 center, float strength)
    {
        if (_waves.Count == 4) _waves.RemoveAt(0);
        _waves.Add((center, 0f, strength));
    }

    /// <param name="strength">The furthest the picture moves, in world units.</param>
    public void Shake(float strength)
    {
        _shake = MathF.Min(0.25f, MathF.Max(strength, _shake * MathF.Max(0f, 1f - _shakeAge / ShakeSeconds)));
        _shakeAge = 0f;
    }

    /// <summary>How far to move the camera. Aiming must use the camera without this.</summary>
    public Vector3 ShakeOffset
    {
        get
        {
            if (!ShakeEnabled || _shakeAge >= ShakeSeconds) return Vector3.Zero;
            float left = 1f - _shakeAge / ShakeSeconds;
            return new Vector3(MathF.Sin(_shakeAge * 91f), MathF.Cos(_shakeAge * 73f), 0) * _shake * left * left;
        }
    }

    /// <summary>The waves still running: where, how many seconds ago and how strong.</summary>
    public Vector4[] Waves => [.. _waves.Select(w => new Vector4(w.Center, w.Age, w.Strength))];

    /// <summary>The light of the latest ring.</summary>
    public (Vector2 Center, Color Color, float Strength) Flash =>
        (_flash.Center, _flash.Color, _flash.Strength * MathF.Pow(MathF.Max(0f, 1f - _flash.Age / FlashSeconds), 2f));

    public void Update(float seconds)
    {
        _shakeAge += seconds;
        _flash.Age += seconds;
        for (int i = _waves.Count - 1; i >= 0; i--)
        {
            _waves[i] = _waves[i] with { Age = _waves[i].Age + seconds };
            if (_waves[i].Age > WaveSeconds) _waves.RemoveAt(i);
        }
        for (int i = 0; i < _particles.Length; i++)
        {
            ref Particle p = ref _particles[i];
            if (p.Age >= p.Life) continue;
            p.Age += seconds;
            p.Position += p.Velocity * seconds;
            p.Velocity *= MathF.Exp(-2.5f * seconds);
        }
    }

    public void Draw(float time)
    {
        foreach (ref readonly Particle p in _particles.AsSpan())
        {
            if (p.Age >= p.Life) continue;
            float left = 1f - p.Age / p.Life;
            var data = new Vector3((float)p.Kind, left, p.Turn);
            switch (p.Kind)
            {
                case Kind.Spark:
                    // The faster it flies, the longer the streak.
                    var flat = new Vector2(p.Velocity.X, p.Velocity.Y);
                    float speed = flat.Length();
                    Vector2 along = speed > 0.01f ? flat / speed : Vector2.UnitX;
                    float width = p.Size * (0.5f + 0.5f * left);
                    _batch.Add(p.Position, new Vector3(along * (width + speed * 0.022f), 0), new Vector3(-along.Y, along.X, 0) * width, p.Color, data);
                    break;
                case Kind.Shard:
                    (float sin, float cos) = MathF.SinCos(p.Turn * 40f + p.Age * (p.Turn - 0.5f) * 18f);
                    float tilt = 0.35f + 0.65f * MathF.Abs(MathF.Cos(p.Age * 7f + p.Turn * 9f)); // tumbling makes it look narrower
                    _batch.Add(p.Position, new Vector3(cos, sin, 0) * p.Size * tilt, new Vector3(-sin, cos, 0) * p.Size, p.Color, data);
                    break;
                case Kind.Puff:
                    _batch.Add(p.Position, p.Size * (1.6f - 0.9f * left), p.Color, data);
                    break;
                case Kind.Ring:
                    _batch.Add(p.Position, p.Size * (1f - left * left * left) / 0.86f, p.Color, data);
                    break;
            }
        }
        _batch.Draw(time);
    }

    public void Unload() => _batch.Unload();

    private void Throw(Kind kind, Vector2 center, int count, float speed, Color color, float size, float life, Vector2 drift)
    {
        for (int i = 0; i < count; i++)
        {
            (float sin, float cos) = MathF.SinCos(_random.NextSingle() * MathF.Tau);
            float strength = speed * (0.25f + 0.75f * _random.NextSingle());
            Put(new Particle
            {
                Kind = kind,
                // Never towards the camera, so sparks pass behind the mines instead of hiding them.
                Position = new Vector3(center, -0.3f),
                Velocity = new Vector3(new Vector2(cos, sin) * strength + drift, -0.4f * strength * _random.NextSingle()),
                Life = life * (0.5f + 0.5f * _random.NextSingle()),
                Size = size * (0.6f + 0.8f * _random.NextSingle()),
                Turn = _random.NextSingle(),
                Color = color,
            });
        }
    }

    private void Put(in Particle particle)
    {
        _particles[_next] = particle;
        _next = (_next + 1) % _particles.Length;
    }
}
