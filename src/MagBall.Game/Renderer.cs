using System.Numerics;
using MagBall.Core;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>
/// Draws the flat simulation as a 3D scene. The physics plane is z = 0, facing the camera. Solid things are drawn by
/// <see cref="Solids"/>, everything made of light by <see cref="Energy"/>, and what surrounds them by
/// <see cref="Backdrop"/> and <see cref="Space"/>.
/// </summary>
public sealed class Renderer
{
    private const float NormalView = 45f;
    private const float NitroView = 51f;

    // The camera position suits a level of this size at 16:9. Other shapes are fitted from there.
    private static readonly Vector3 CameraPosition = new(0, -8.8f, 26.4f);
    private static readonly Vector2 ReferenceHalfSize = new(15, 9);
    private const float ReferenceAspect = 16f / 9f;

    private readonly Backdrop _backdrop = new();
    private readonly Space _space = new();
    private readonly Solids _solids = new();
    private readonly Energy _energy = new();
    private readonly Lights _lights = new();
    private readonly Glow _glow = new();
    private readonly Lens _lens = new();
    private Camera3D _camera = new(CameraPosition, Vector3.Zero, Vector3.UnitY, NormalView, CameraProjection.Perspective);
    private float _view = NormalView;
    private float _time;
    private Vector2 _shift; // follows the ball smoothly, so that the sky doesn't jump when a run starts over
    private int _theme = 1;

    public Effects Effects { get; } = new();
    public bool GlowEnabled { get; set; } = true;
    public Quality Quality { get; set; } = Quality.Medium;

    /// <summary>Changes the surroundings to those of a world, counted from 1. Call it before drawing starts.</summary>
    public void Show(int world) => _theme = world;

    /// <summary>The point on the physics plane under a window position.</summary>
    public Vector2 ToWorld(Vector2 screen)
    {
        Ray ray = Raylib.GetScreenToWorldRay(screen, _camera);
        Vector3 hit = ray.Position + ray.Direction * (-ray.Position.Z / ray.Direction.Z);
        return new Vector2(hit.X, hit.Y);
    }

    public Vector2 ToScreen(Vector2 world) => Raylib.GetWorldToScreen(new Vector3(world, 0), _camera);

    public void ClearTrail() => _energy.ClearTrail();

    /// <summary>Moves the camera. Call before <see cref="ToWorld"/> so the mouse matches what is drawn.</summary>
    public void Update(World world, float seconds)
    {
        _time += seconds;
        Effects.Update(seconds);

        // The view widens during a burn, which is what sells the speed.
        float view = world.Burning ? NitroView : NormalView;
        _view += (view - _view) * (1f - MathF.Exp(-6f * seconds));
        _shift += (world.DrawPosition / world.Level.HalfSize - _shift) * (1f - MathF.Exp(-1.5f * seconds));

        Vector2 size = world.Level.HalfSize / ReferenceHalfSize;
        _camera.Position = CameraPosition * MathF.Max(size.X, size.Y);
        // It leans with the ball a little. What is closer then moves more than what is further away, which shows the depth.
        var lean = new Vector3(_shift.X * 0.9f, _shift.Y * 0.5f, 0) * MathF.Max(size.X, size.Y);
        _camera.Position += lean;
        _camera.Target = lean * 0.12f;

        // In windows narrower than 16:9, widen the view so the sides stay visible.
        float aspect = (float)Raylib.GetScreenWidth() / Raylib.GetScreenHeight();
        float slope = MathF.Tan(_view * MathF.PI / 360f) * MathF.Max(1f, ReferenceAspect / aspect);
        _camera.FovY = MathF.Atan(slope) * 360f / MathF.PI;
    }

    /// <param name="target">The anchor a new click would grab, if any. Not always the one that is held.</param>
    /// <param name="recordTrail">False while the game is paused.</param>
    /// <param name="ghost">The run to fly beside, if any.</param>
    public void Draw(World world, int? target, bool recordTrail, Ghost? ghost)
    {
        if (recordTrail) _energy.Record(world);
        int? active = world.Attached ?? target;
        _backdrop.Show(_theme); // paints into its own picture, so it can't wait until the scene has begun
        _lights.Collect(world, active, Effects.Flash, _time, Quality switch { Quality.Low => 3, Quality.Medium => 6, _ => Lights.Limit });
        Camera3D camera = _camera;
        camera.Position += Effects.ShakeOffset;
        camera.Target += Effects.ShakeOffset;

        bool high = Quality == Quality.High;
        var size = new Vector2(Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
        if (high) size = _lens.Begin();
        _backdrop.Draw(size, _shift, _time);
        Raylib.BeginMode3D(camera);
        // 23 units fit into the height of a level of normal size.
        _space.Draw(world, Theme.For(_theme), _lights, Effects.Waves, _time, 23f * camera.Position.Z / CameraPosition.Z / size.Y);
        DrawScene((int)size.Y, bright: false);
        Raylib.EndMode3D();
        if (high) Lens.End();

        int rows = Quality switch { Quality.Low => 180, Quality.Medium => 270, _ => 540 };
        if (GlowEnabled) _glow.Paint(rows, camera, () => DrawScene(rows, bright: true));
        if (high) _lens.Show(GlowEnabled ? _glow.Picture : default, WavesOnScreen(), (_view - NormalView) / (NitroView - NormalView), _time);
        else if (GlowEnabled) _glow.AddToScreen(1f);

        void DrawScene(int height, bool bright)
        {
            _energy.Aim(height, bright);
            _energy.DrawBehind(world, target, _time);
            _solids.Draw(world, active, _theme, _lights, camera.Position, _time, bright);
            Effects.Draw(_time);
            _energy.DrawFront(world, ghost, _time);
            _solids.DrawWalls(world, _theme, _lights, camera.Position, _time, bright); // last, because glass must blend over everything behind it
        }
    }

    public void Unload()
    {
        _backdrop.Unload();
        _space.Unload();
        _solids.Unload();
        _energy.Unload();
        _glow.Unload();
        _lens.Unload();
        Effects.Unload();
    }

    /// <summary>The shock waves as the lens needs them, in parts of the picture height and with y from the bottom.</summary>
    private Vector4[] WavesOnScreen()
    {
        var size = new Vector2(Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
        Vector4[] waves = Effects.Waves;
        for (int i = 0; i < waves.Length; i++)
        {
            Vector2 at = ToScreen(new Vector2(waves[i].X, waves[i].Y)) / size;
            float age = waves[i].Z;
            float unit = CameraPosition.Z / _camera.Position.Z / 23f;
            waves[i] = new Vector4(at.X, 1f - at.Y, age * 17f * unit, waves[i].W * MathF.Exp(-age * 3.5f));
        }
        return waves;
    }
}
