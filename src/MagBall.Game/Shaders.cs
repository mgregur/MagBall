using System.Numerics;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>
/// Loads shaders that are written once for Windows and the browser. The browser has an older shader language, so they
/// use its names, and on Windows the first lines translate them.
/// </summary>
public static class Shaders
{
    private static readonly string VertexHeader = OperatingSystem.IsBrowser()
        ? "#version 100\n"
        : "#version 330\n#define attribute in\n#define varying out\n";

    private static readonly string FragmentHeader = OperatingSystem.IsBrowser()
        ? "#version 100\nprecision highp float;\n#define finalColor gl_FragColor\n"
        : "#version 330\n#define varying in\n#define texture2D texture\nout vec4 finalColor;\n";

    /// <summary>Smooth random values. Everything cloudy or burning is made of these.</summary>
    public const string Noise = """
        float hash(vec2 p)
        {
            vec3 q = fract(vec3(p.xyx) * 0.1031);
            q += dot(q, q.yzx + 33.33);
            return fract((q.x + q.y) * q.z);
        }
        float noise(vec2 p)
        {
            vec2 cell = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(hash(cell), hash(cell + vec2(1.0, 0.0)), f.x),
                       mix(hash(cell + vec2(0.0, 1.0)), hash(cell + vec2(1.0, 1.0)), f.x), f.y);
        }
        float clouds(vec2 p)
        {
            float sum = 0.0, part = 0.5;
            for (int i = 0; i < 5; i++)
            {
                sum += noise(p) * part;
                p = mat2(1.6, 1.2, -1.2, 1.6) * p + 7.3;
                part *= 0.5;
            }
            return sum;
        }

        """;

    /// <param name="vertex">Null for raylib's own, which passes on fragTexCoord and fragColor.</param>
    public static Shader Load(string? vertex, string fragment)
    {
        Shader shader = Raylib.LoadShaderFromMemory(vertex is null ? null : VertexHeader + vertex, FragmentHeader + fragment);
        // Raylib quietly uses its own shader when one doesn't compile, and the game would look subtly wrong.
        if (shader.Id == 0 || shader.Id == Rlgl.GetShaderIdDefault()) throw new InvalidOperationException("A shader doesn't compile:\n" + fragment);
        return shader;
    }

    public static void Set(Shader shader, string name, float value) =>
        Raylib.SetShaderValue(shader, Raylib.GetShaderLocation(shader, name), value, ShaderUniformDataType.Float);

    public static void Set(Shader shader, string name, Vector2 value) =>
        Raylib.SetShaderValue(shader, Raylib.GetShaderLocation(shader, name), value, ShaderUniformDataType.Vec2);

    public static void Set(Shader shader, string name, Vector3 value) =>
        Raylib.SetShaderValue(shader, Raylib.GetShaderLocation(shader, name), value, ShaderUniformDataType.Vec3);

    public static void Set(Shader shader, string name, Vector4 value) =>
        Raylib.SetShaderValue(shader, Raylib.GetShaderLocation(shader, name), value, ShaderUniformDataType.Vec4);

    /// <summary>Red, green and blue from 0 to 1.</summary>
    public static Vector3 Rgb(Color color) => new Vector3(color.R, color.G, color.B) / 255f;
}
