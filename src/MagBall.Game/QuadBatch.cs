using System.Numerics;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>
/// Many flat, see-through shapes that share a shader, drawn in one go. A call into raylib for every corner would be
/// slow in the browser, so the corners are collected here first.
/// </summary>
/// <remarks>
/// The shader gets <c>uv</c> from -1 to 1, <c>tint</c>, three free numbers in <c>data</c>, and the <c>place</c> in the
/// world. It must return colour already multiplied by its alpha. An alpha of 0 then adds pure light, and 1 covers
/// what is behind it, so one batch can do both.
/// </remarks>
public sealed class QuadBatch
{
    private const int Corners = 6; // two triangles
    private const string Vertex = """
        attribute vec3 vertexPosition;
        attribute vec2 vertexTexCoord;
        attribute vec3 vertexNormal;
        attribute vec4 vertexColor;
        uniform mat4 mvp;
        varying vec2 uv;
        varying vec4 tint;
        varying vec3 data;
        varying vec3 place;
        void main()
        {
            uv = vertexTexCoord;
            tint = vertexColor;
            data = vertexNormal;
            place = vertexPosition;
            gl_Position = mvp * vec4(vertexPosition, 1.0);
        }
        """;

    private const string FragmentStart = """
        varying vec2 uv;
        varying vec4 tint;
        varying vec3 data;
        varying vec3 place;
        uniform float time;

        """;

    private readonly Vector3[] _positions, _data;
    private readonly Vector2[] _uvs;
    private readonly Color[] _tints;
    private readonly int _capacity;
    private Mesh _mesh;
    private Material _material;
    private int _count;

    /// <param name="fragment">The shader, without the inputs listed above.</param>
    /// <param name="capacity">Quads beyond this are left out.</param>
    public QuadBatch(string fragment, int capacity)
    {
        _capacity = capacity;
        int corners = capacity * Corners;
        (_positions, _data, _uvs, _tints) = (new Vector3[corners], new Vector3[corners], new Vector2[corners], new Color[corners]);
        _mesh = new Mesh(corners, capacity * 2);
        _mesh.AllocVertices();
        _mesh.AllocTexCoords();
        _mesh.AllocNormals();
        _mesh.AllocColors();
        Raylib.UploadMesh(ref _mesh, true);
        Shader = Shaders.Load(Vertex, FragmentStart + fragment);
        _material = Raylib.LoadMaterialDefault();
        _material.Shader = Shader;
    }

    /// <summary>For setting further uniforms before <see cref="Draw"/>.</summary>
    public Shader Shader { get; }

    /// <summary>A square facing the camera.</summary>
    public void Add(Vector3 center, float radius, Color tint, Vector3 data = default) =>
        Add(center, new Vector3(radius, 0, 0), new Vector3(0, radius, 0), tint, data);

    /// <summary>A rectangle around a centre. The axes reach from there to the right and the upper edge.</summary>
    public void Add(Vector3 center, Vector3 right, Vector3 up, Color tint, Vector3 data = default) =>
        Add(center - right - up, center + right - up, center + right + up, center - right + up, tint, tint, data);

    /// <summary>Any four corners. A strip of these can bend and change colour along the way, like a trail.</summary>
    /// <param name="start">The tint on the left, where uv.x is -1.</param>
    /// <param name="end">The tint on the right.</param>
    public void Add(Vector3 bottomLeft, Vector3 bottomRight, Vector3 topRight, Vector3 topLeft, Color start, Color end, Vector3 data = default)
    {
        if (_count == _capacity) return;
        int i = _count++ * Corners;
        Put(bottomLeft, new(-1, -1), start);
        Put(bottomRight, new(1, -1), end);
        Put(topRight, new(1, 1), end);
        Put(bottomLeft, new(-1, -1), start);
        Put(topRight, new(1, 1), end);
        Put(topLeft, new(-1, 1), start);

        void Put(Vector3 position, Vector2 uv, Color tint)
        {
            _positions[i] = position;
            _uvs[i] = uv;
            _tints[i] = tint;
            _data[i++] = data;
        }
    }

    /// <summary>Draws and forgets everything added since the last time. Call in 3D mode.</summary>
    public void Draw(float time)
    {
        if (_count == 0) return;
        int corners = _count * Corners;
        Raylib.UpdateMeshBuffer<Vector3>(_mesh, 0, _positions.AsSpan(0, corners), 0);
        Raylib.UpdateMeshBuffer<Vector2>(_mesh, 1, _uvs.AsSpan(0, corners), 0);
        Raylib.UpdateMeshBuffer<Vector3>(_mesh, 2, _data.AsSpan(0, corners), 0);
        Raylib.UpdateMeshBuffer<Color>(_mesh, 3, _tints.AsSpan(0, corners), 0);
        Shaders.Set(Shader, "time", time);

        Rlgl.DrawRenderBatchActive(); // what raylib still holds back has to go behind these
        Raylib.BeginBlendMode(BlendMode.AlphaPremultiply);
        Rlgl.DisableBackfaceCulling();
        Rlgl.DisableDepthMask(); // light doesn't hide what is behind it
        Mesh part = _mesh;
        part.VertexCount = corners;
        part.TriangleCount = _count * 2;
        Raylib.DrawMesh(part, _material, Matrix4x4.Identity);
        Rlgl.EnableDepthMask();
        Rlgl.EnableBackfaceCulling();
        Raylib.EndBlendMode();
        _count = 0;
    }

    public void Unload()
    {
        Raylib.UnloadMesh(_mesh);
        Raylib.UnloadMaterial(_material); // with its shader
    }
}
