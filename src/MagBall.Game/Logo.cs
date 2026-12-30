using System.Numerics;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>
/// The name on the title screen. The letters are drawn once into a picture together with two blurred copies: a tight one
/// that tells the shader where their edges slope, and a wide one that is the light around them.
/// </summary>
public sealed class Logo
{
    private const string Name = "MAGBALL";

    // Powers of two, because the browser needs them for a picture that is scaled down smoothly.
    private const int PictureWidth = 2048, PictureHeight = 512;
    private const float LettersWidth = 1560;

    private const string Blur = """
        varying vec2 fragTexCoord;
        uniform sampler2D texture0;
        void main()
        {
            vec2 texel = vec2(1.0 / 2048.0, 1.0 / 512.0);
            float tight = 0.0, wide = 0.0, sum = 0.0;
            for (int y = -7; y <= 7; y++)
            for (int x = -7; x <= 7; x++)
            {
                vec2 offset = vec2(float(x), float(y));
                float weight = exp(-dot(offset, offset) * 0.075);
                tight += texture2D(texture0, fragTexCoord + offset * texel * 1.3).r * weight;
                // Rarer samples from a smaller copy, or this one would show stripes.
                wide += texture2D(texture0, fragTexCoord + offset * texel * 11.0, 3.0).r * weight;
                sum += weight;
            }
            finalColor = vec4(texture2D(texture0, fragTexCoord).r, tight / sum, wide / sum, 1.0);
        }
        """;

    private const string Paint = """
        varying vec2 fragTexCoord;
        varying vec4 fragColor;
        uniform sampler2D texture0;
        uniform float time;

        const vec3 blue = vec3(0.36, 0.78, 1.0);
        const vec3 purple = vec3(0.77, 0.55, 1.0);
        const vec3 orange = vec3(1.0, 0.59, 0.24);

        void main()
        {
            vec3 letters = texture2D(texture0, fragTexCoord).rgb;
            vec2 uv = vec2(fragTexCoord.x, 1.0 - fragTexCoord.y); // y runs down
            vec2 at = (uv - 0.5) * vec2(4.0, 1.0);
            vec2 texel = vec2(3.0 / 2048.0, -3.0 / 512.0);
            vec2 slope = vec2(texture2D(texture0, fragTexCoord + vec2(texel.x, 0.0)).g - texture2D(texture0, fragTexCoord - vec2(texel.x, 0.0)).g,
                              texture2D(texture0, fragTexCoord + vec2(0.0, texel.y)).g - texture2D(texture0, fragTexCoord - vec2(0.0, texel.y)).g);

            // Polished metal: pale at the top, a dark horizon, then lit from below by the colours of beam and exit.
            float down = clamp((uv.y - 0.28) / 0.44, 0.0, 1.0);
            vec3 below = mix(blue, purple, smoothstep(0.2, 0.85, uv.x));
            vec3 face = down < 0.52 ? mix(vec3(1.0), below * 0.55 + 0.4, down / 0.52) : mix(below * 0.55, below * 1.05 + 0.12, (down - 0.52) / 0.48);
            face += clamp(dot(slope, vec2(0.5, 0.86)) * 3.4, -0.3, 0.6);

            float sweep = fract(time * 0.14) * 9.0 - 3.5;
            float beam = (at.x + at.y * 0.6 - sweep) * 5.0;
            face += exp(-beam * beam) * 0.6;

            vec3 color = face * letters.r;
            color += below * letters.b * (0.75 + 0.1 * sin(time * 1.3)) * (1.0 - letters.r);

            // The ball on its orbit. The far side of the ring passes behind the letters.
            vec2 turned = vec2(at.x * 0.9945 + at.y * 0.1045, at.y * 0.9945 - at.x * 0.1045);
            vec2 size = vec2(1.78, 0.33);
            float around = atan(turned.y / size.y, turned.x / size.x);
            float away = length(turned / size), off = away * (away - 1.0) / max(0.001, length(turned / (size * size)));
            float angle = time * 0.55;
            float behind = fract((angle - around) / 6.2832); // how far back along the orbit the ball was here
            float tail = pow(1.0 - behind, 5.0);
            float front = turned.y > 0.0 ? 1.0 : 1.0 - letters.r;
            float width = 0.0035 + 0.008 * tail;
            vec3 ring = mix(blue * 0.35, orange * 1.5, tail) * (smoothstep(width + 0.004, width, abs(off)) + 0.22 * exp(-abs(off) * 55.0) * (0.35 + tail));
            color += ring * front;

            vec2 ball = vec2(cos(angle), sin(angle)) * size;
            float far = length(turned - ball) / 0.052;
            float ballFront = ball.y > 0.0 ? 1.0 : 1.0 - letters.r;
            float solid = smoothstep(1.0, 0.86, far) * ballFront;
            vec3 surface = mix(vec3(1.0, 0.95, 0.82), orange, smoothstep(0.1, 0.9, length(turned - ball + vec2(0.014, 0.018)) / 0.052));
            color = mix(color, surface, solid) + orange * exp(-far * 0.85) * 0.95 * ballFront * (1.0 - solid) * smoothstep(0.5, 0.36, abs(at.y));

            finalColor = vec4(color, max(letters.r, solid)) * fragColor.a;
        }
        """;

    private readonly Shader _paint = Shaders.Load(null, Paint);
    private readonly RenderTexture2D _picture;

    public Logo(string assets) => _picture = Bake(assets);

    /// <param name="left">Where the first letter starts, and not the light around it.</param>
    /// <param name="width">Of the letters.</param>
    public void Draw(float left, float middle, float width, float time, float opacity)
    {
        float scale = width / LettersWidth;
        var area = new Rectangle(left - (PictureWidth - LettersWidth) / 2 * scale, middle - PictureHeight * scale / 2, PictureWidth * scale, PictureHeight * scale);
        Raylib.BeginBlendMode(BlendMode.AlphaPremultiply);
        Raylib.BeginShaderMode(_paint);
        Shaders.Set(_paint, "time", time);
        Raylib.DrawTexturePro(_picture.Texture, new Rectangle(0, 0, PictureWidth, -PictureHeight), area, Vector2.Zero, 0, Raylib.Fade(Color.White, opacity));
        Raylib.EndShaderMode();
        Raylib.EndBlendMode();
    }

    public void Unload()
    {
        Raylib.UnloadShader(_paint);
        Raylib.UnloadRenderTexture(_picture);
    }

    private static RenderTexture2D Bake(string assets)
    {
        int[] characters = [.. Name.Distinct()];
        Font font = Raylib.LoadFontEx(Path.Combine(assets, "Oxanium-Medium.ttf"), 400, characters, characters.Length);
        Raylib.SetTextureFilter(font.Texture, TextureFilter.Bilinear);
        Shader blur = Shaders.Load(null, Blur);
        RenderTexture2D sharp = Create(), result = Create();

        float size = 400 * LettersWidth / Raylib.MeasureTextEx(font, Name, 400, 0).X;
        Raylib.BeginTextureMode(sharp);
        Raylib.ClearBackground(Color.Black);
        Raylib.DrawTextEx(font, Name, new Vector2((PictureWidth - LettersWidth) / 2, (PictureHeight - size) / 2), size, 0, Color.White);
        Raylib.EndTextureMode();
        Raylib.GenTextureMipmaps(ref sharp.Texture);
        Raylib.SetTextureFilter(sharp.Texture, TextureFilter.Trilinear);

        Raylib.BeginTextureMode(result);
        Raylib.BeginShaderMode(blur);
        Raylib.DrawTextureRec(sharp.Texture, new Rectangle(0, 0, PictureWidth, -PictureHeight), Vector2.Zero, Color.White);
        Raylib.EndShaderMode();
        Raylib.EndTextureMode();
        Raylib.GenTextureMipmaps(ref result.Texture);
        Raylib.SetTextureFilter(result.Texture, TextureFilter.Trilinear);

        Raylib.UnloadRenderTexture(sharp);
        Raylib.UnloadShader(blur);
        Raylib.UnloadFont(font);
        return result;

        static RenderTexture2D Create()
        {
            RenderTexture2D target = Raylib.LoadRenderTexture(PictureWidth, PictureHeight);
            Raylib.SetTextureWrap(target.Texture, TextureWrap.Clamp);
            return target;
        }
    }
}
