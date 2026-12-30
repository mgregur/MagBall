using System.Numerics;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>
/// The light around bright things. They are drawn a second time into a small picture. That is shrunk again and again
/// and then added up from the smallest to the largest, which gives a sharp light close by and a wide soft one around it.
/// </summary>
public sealed class Glow
{
    private const int Levels = 6;

    // Both use the spaces between pixels, where the graphics card mixes four of them for free.
    private const string Shrink = """
        varying vec2 fragTexCoord;
        uniform sampler2D texture0;
        uniform vec2 pixel;
        void main()
        {
            vec3 sum = texture2D(texture0, fragTexCoord).rgb * 4.0;
            sum += texture2D(texture0, fragTexCoord + pixel).rgb;
            sum += texture2D(texture0, fragTexCoord - pixel).rgb;
            sum += texture2D(texture0, fragTexCoord + vec2(pixel.x, -pixel.y)).rgb;
            sum += texture2D(texture0, fragTexCoord - vec2(pixel.x, -pixel.y)).rgb;
            finalColor = vec4(sum / 8.0, 1.0);
        }
        """;

    private const string Widen = """
        varying vec2 fragTexCoord;
        varying vec4 fragColor;
        uniform sampler2D texture0;
        uniform vec2 pixel;
        void main()
        {
            vec3 sum = texture2D(texture0, fragTexCoord + vec2(-pixel.x, pixel.y) * 0.5).rgb * 2.0;
            sum += texture2D(texture0, fragTexCoord + vec2(pixel.x, pixel.y) * 0.5).rgb * 2.0;
            sum += texture2D(texture0, fragTexCoord + vec2(pixel.x, -pixel.y) * 0.5).rgb * 2.0;
            sum += texture2D(texture0, fragTexCoord + vec2(-pixel.x, -pixel.y) * 0.5).rgb * 2.0;
            sum += texture2D(texture0, fragTexCoord + vec2(pixel.x, 0.0)).rgb;
            sum += texture2D(texture0, fragTexCoord - vec2(pixel.x, 0.0)).rgb;
            sum += texture2D(texture0, fragTexCoord + vec2(0.0, pixel.y)).rgb;
            sum += texture2D(texture0, fragTexCoord - vec2(0.0, pixel.y)).rgb;
            finalColor = vec4(sum / 12.0 * fragColor.a, 1.0);
        }
        """;

    private readonly Shader _shrink = Shaders.Load(null, Shrink), _widen = Shaders.Load(null, Widen);
    private readonly RenderTexture2D[] _pictures = new RenderTexture2D[Levels];
    private (int Width, int Height) _size;

    /// <summary>The finished light, to be added to the scene. It is stored upside down.</summary>
    public Texture2D Picture => _pictures[0].Texture;

    /// <param name="rows">The height of the largest picture. The same in every window, so the light is as wide on a
    /// 4K screen as in a small window.</param>
    /// <param name="drawBright">Draws the things that glow, seen by the same camera as the scene.</param>
    public void Paint(int rows, Camera3D camera, Action drawBright)
    {
        Fit(Math.Max(1, rows * Raylib.GetScreenWidth() / Math.Max(1, Raylib.GetScreenHeight())), rows);
        Raylib.BeginTextureMode(_pictures[0]);
        Raylib.ClearBackground(Color.Black);
        Raylib.BeginMode3D(camera);
        drawBright();
        Raylib.EndMode3D();
        Raylib.EndTextureMode();

        for (int i = 1; i < Levels; i++) Pass(_shrink, _pictures[i - 1], _pictures[i], 1f);
        for (int i = Levels - 1; i > 0; i--)
        {
            Raylib.BeginBlendMode(BlendMode.AddColors);
            Pass(_widen, _pictures[i], _pictures[i - 1], 0.8f);
            Raylib.EndBlendMode();
        }
    }

    /// <summary>Adds the light without a lens. The brighter the screen already is, the less is added, so that bright things
    /// keep their colour instead of turning white.</summary>
    public void AddToScreen(float strength)
    {
        const int one = 1, oneMinusScreen = 0x0307, add = 0x8006; // OpenGL's numbers
        Rlgl.SetBlendFactors(oneMinusScreen, one, add);
        Raylib.BeginBlendMode(BlendMode.Custom);
        Raylib.DrawTexturePro(Picture, Upright(Picture), new Rectangle(0, 0, Raylib.GetScreenWidth(), Raylib.GetScreenHeight()),
            Vector2.Zero, 0f, Raylib.ColorBrightness(Color.White, strength - 1f));
        Raylib.EndBlendMode();
    }

    public void Unload()
    {
        Raylib.UnloadShader(_shrink);
        Raylib.UnloadShader(_widen);
        if (_size.Width > 0) foreach (RenderTexture2D picture in _pictures) Raylib.UnloadRenderTexture(picture);
    }

    private void Fit(int width, int height)
    {
        if (_size == (width, height)) return;
        for (int i = 0; i < Levels; i++)
        {
            if (_size.Width > 0) Raylib.UnloadRenderTexture(_pictures[i]);
            _pictures[i] = Raylib.LoadRenderTexture(Math.Max(1, width >> i), Math.Max(1, height >> i));
            Raylib.SetTextureFilter(_pictures[i].Texture, TextureFilter.Bilinear);
            Raylib.SetTextureWrap(_pictures[i].Texture, TextureWrap.Clamp);
        }
        _size = (width, height);
    }

    private static void Pass(Shader shader, RenderTexture2D from, RenderTexture2D to, float strength)
    {
        Raylib.BeginTextureMode(to);
        Raylib.BeginShaderMode(shader);
        Shaders.Set(shader, "pixel", new Vector2(1f / from.Texture.Width, 1f / from.Texture.Height));
        Raylib.DrawTexturePro(from.Texture, Upright(from.Texture), new Rectangle(0, 0, to.Texture.Width, to.Texture.Height),
            Vector2.Zero, 0f, Raylib.Fade(Color.White, strength));
        Raylib.EndShaderMode();
        Raylib.EndTextureMode();
    }

    // Pictures that were drawn into are stored upside down.
    private static Rectangle Upright(Texture2D picture) => new(0, 0, picture.Width, -picture.Height);
}
