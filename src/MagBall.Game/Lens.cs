using System.Numerics;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>
/// The last step on high quality. The scene is drawn into a picture with more pixels than the screen, which keeps its
/// edges smooth, and then seen through a lens: shock waves bend it, colours split a little towards the corners, and
/// bright light fades out softly instead of turning flat white.
/// </summary>
public sealed class Lens
{
    // Twice as wide and high as the screen up to 2560 x 1600. Larger screens have fine pixels anyway.
    private const float MostPixels = 16_400_000;

    private const string Fragment = """
        varying vec2 fragTexCoord;
        uniform sampler2D texture0;
        uniform sampler2D glow;
        uniform vec4 waves[4]; // x, y, radius and strength, all in heights of the picture
        uniform float aspect;
        uniform float rush;    // from 0 to 1 while nitro burns
        uniform float time;

        float grain(vec2 p)
        {
            vec3 q = fract(vec3(p.xyx) * 0.1031);
            q += dot(q, q.yzx + 33.33);
            return fract((q.x + q.y) * q.z);
        }

        void main()
        {
            vec2 at = fragTexCoord;
            vec2 middle = (at - 0.5) * vec2(aspect, 1.0);
            vec2 bend = vec2(0.0);
            for (int i = 0; i < 4; i++)
            {
                if (waves[i].w <= 0.0) break;
                vec2 away = (at - waves[i].xy) * vec2(aspect, 1.0);
                float far = max(length(away), 0.0001);
                float front = (far - waves[i].z) / 0.035;
                bend -= away / far * exp(-front * front) * waves[i].w * 0.012;
            }
            vec2 shift = bend / vec2(aspect, 1.0);
            float corner = dot(middle, middle);
            vec2 split = middle * (0.0012 + 0.0040 * rush) * corner + shift * 0.35;

            vec3 color;
            color.r = texture2D(texture0, at + shift + split).r;
            color.g = texture2D(texture0, at + shift).g;
            color.b = texture2D(texture0, at + shift - split).b;

            // During a burn the edges of the picture smear outwards.
            if (rush > 0.01)
            {
                vec3 smear = color;
                float reach = smoothstep(0.12, 0.8, corner) * rush * 0.014;
                for (int i = 1; i < 7; i++) smear += texture2D(texture0, at - (at - 0.5) * reach * (float(i) - grain(gl_FragCoord.xy))).rgb;
                color = smear / 7.0;
            }

            vec3 light = texture2D(glow, at + shift).rgb;
            color += light;
            // Leaves everything below 0.75 as it is and squeezes the rest, which keeps the hue of bright light.
            float top = max(color.r, max(color.g, color.b));
            float soft = top < 0.75 ? top : 0.75 + 0.25 * (1.0 - exp(-(top - 0.75) / 0.25));
            color *= soft / max(top, 0.0001);
            color = mix(color, vec3(1.0), smoothstep(1.1, 3.0, top) * 0.55);

            color *= 1.0 - 0.30 * smoothstep(0.25, 1.05, corner);
            color += (grain(gl_FragCoord.xy + fract(time) * 61.0) - 0.5) / 160.0; // hides steps in dark gradients
            finalColor = vec4(color, 1.0);
        }
        """;

    private readonly Shader _shader = Shaders.Load(null, Fragment);
    private RenderTexture2D _scene;

    /// <summary>Starts drawing the scene. Returns how many pixels it is large.</summary>
    public Vector2 Begin()
    {
        int width = Raylib.GetScreenWidth(), height = Raylib.GetScreenHeight();
        float scale = Math.Clamp(MathF.Sqrt(MostPixels / Math.Max(1f, (float)width * height)), 1f, 2f);
        (width, height) = ((int)(width * scale), (int)(height * scale));
        if (_scene.Texture.Width != width || _scene.Texture.Height != height)
        {
            if (_scene.Id != 0) Raylib.UnloadRenderTexture(_scene);
            _scene = Raylib.LoadRenderTexture(width, height);
            Raylib.SetTextureFilter(_scene.Texture, TextureFilter.Bilinear);
            Raylib.SetTextureWrap(_scene.Texture, TextureWrap.Clamp);
        }
        Raylib.BeginTextureMode(_scene);
        Raylib.ClearBackground(Color.Black); // also forgets how far away everything was in the last frame
        return new Vector2(width, height);
    }

    public static void End() => Raylib.EndTextureMode();

    /// <param name="waves">Shock waves in parts of the picture height: x, y, radius and strength.</param>
    /// <param name="rush">From 0 to 1 while nitro burns.</param>
    public void Show(Texture2D glow, ReadOnlySpan<Vector4> waves, float rush, float time)
    {
        var size = new Vector2(Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
        Span<Vector4> all = stackalloc Vector4[4];
        waves[..Math.Min(4, waves.Length)].CopyTo(all);
        Raylib.BeginShaderMode(_shader);
        Raylib.SetShaderValueV(_shader, Raylib.GetShaderLocation(_shader, "waves"), all, ShaderUniformDataType.Vec4, 4);
        Shaders.Set(_shader, "aspect", size.X / size.Y);
        Shaders.Set(_shader, "rush", rush);
        Shaders.Set(_shader, "time", time);
        Raylib.SetShaderValueTexture(_shader, Raylib.GetShaderLocation(_shader, "glow"), glow);
        // Both pictures are stored upside down.
        Raylib.DrawTexturePro(_scene.Texture, new Rectangle(0, 0, _scene.Texture.Width, -_scene.Texture.Height),
            new Rectangle(0, 0, size.X, size.Y), Vector2.Zero, 0f, Color.White);
        Raylib.EndShaderMode();
    }

    public void Unload()
    {
        Raylib.UnloadShader(_shader);
        if (_scene.Id != 0) Raylib.UnloadRenderTexture(_scene);
    }
}
