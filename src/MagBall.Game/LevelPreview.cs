using System.Numerics;
using MagBall.Core;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>A small map of a level, for its card on the level screen.</summary>
public static class LevelPreview
{
    /// <param name="strength">1 in full colour, less for levels that are still locked.</param>
    public static void Draw(UiShapes shapes, Level level, Rectangle area, float strength)
    {
        // The same scale for all, so that a big level looks big. The largest ones only just fit.
        float scale = MathF.Min(area.Width / MathF.Max(32, level.HalfSize.X * 2), area.Height / MathF.Max(18, level.HalfSize.Y * 2));
        Vector2 middle = new(area.X + area.Width / 2, area.Y + area.Height / 2);

        // Far things first. Glass and exit last, because they matter most.
        foreach (Well well in level.Wells) shapes.Light(At(well.Center), new Vector2(well.Radius * scale * 1.3f), Palette.Well, 0.9f * strength);
        foreach (Wall wall in level.Walls)
        {
            Vector2 size = Vector2.Max(wall.Size * scale, new Vector2(2f));
            shapes.Solid(new Rectangle(At(wall.Center) - size / 2, size), Tint(wall.Breakable ? Palette.Nitro : Palette.Wall), 1, wall.Breakable ? 0.3f : 0f);
        }
        foreach (Hazard mine in level.Hazards) shapes.Dot(At(mine.Center), MathF.Max(1.8f, mine.Radius * scale), Tint(Palette.Hazard), 0.25f);
        foreach (Anchor anchor in level.Anchors)
        {
            Color color = Tint(anchor.Repels ? Palette.Repeller : Palette.Anchor);
            if (!anchor.Repels) shapes.Ring(At(anchor.Center), 2.5f * scale, color with { A = (byte)(color.A * 0.45f) }, 0.08f);
            shapes.Dot(At(anchor.Center), 2.6f, color, 0.4f);
        }
        for (int i = 0; i < level.Portals.Count; i++)
            foreach (Vector2 end in new[] { level.Portals[i].First, level.Portals[i].Second })
                shapes.Ring(At(end), 1f * scale, Tint(Palette.Portals[i]), 0.35f);
        if (level.Exit is { } exit) shapes.Ring(At(exit), World.ExitRadius * scale, Tint(Palette.Exit), 0.3f);
        shapes.Dot(At(level.Start), 2.4f, Tint(Palette.Ball), 0.5f);

        Vector2 At(Vector2 point) => middle + new Vector2(point.X, -point.Y) * scale;
        Color Tint(Color color) => color with { A = (byte)(255 * strength) };
    }
}
