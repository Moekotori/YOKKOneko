using System;
using Godot;

namespace YokkoNeko.Gameplay;

// Only relocate the default opponent list. Test the skin's actual transparent
// windows before placing text across an illustration or the playable columns.
internal static class RivalPlacement
{
    public static void Arrange(PlayField field, PlayArea area, StageClearance skin)
    {
        var hud = field.Widgets;
        var item = hud.Difference;
        if (!item.Enabled || !item.Original) return;
        var screen = field.Size;
        var lanes = area.Bounds;
        var preferred = item.Bounds;
        var size = preferred.Size;
        var overlay = skin.Overlay(field, area);
        float overlayX = area.Map(Vector2.Zero).X;
        Span<Vector2> gaps = stackalloc Vector2[StageBorder.MaxGaps];
        Span<Vector2> openings = stackalloc Vector2[StageBorder.MaxGaps];
        float best = float.PositiveInfinity;
        var choice = preferred;
        // On narrow screens try a smaller board in a clear slot before
        // allowing the list over a painted margin. Always protect the notes.
        for (int pass = 0; pass < 2 && float.IsPositiveInfinity(best); pass++)
        for (int side = 1; side >= -1; side -= 2)
        {
            bool right = side > 0;
            float edge = right ? lanes.End.X : lanes.Position.X;
            float room = (right ? screen.X - edge : edge) - 16;
            if (room < size.X * .68f + 16) continue;
            var art = skin.Side(field, area, right);
            float target = right ? preferred.Position.X : screen.X - preferred.End.X;
            for (int step = 0; step <= 128; step++)
            {
                float delta = ((step + 1) / 2) * screen.Y / 64;
                if (delta >= best) break;
                float y = preferred.Position.Y + (step % 2 == 0 ? delta : -delta);
                if (y < 12 || y + size.Y > screen.Y - 12) continue;
                float center = y + size.Y / 2;
                gaps[0] = new(0, room);
                int count = pass != 0 || art.Mask == null ? 1 : art.Gaps(gaps, center, size.Y, room);
                openings[0] = new(0, screen.X);
                bool checkOverlay = pass == 0 && overlay.Mask != null;
                int windows = checkOverlay ? overlay.Gaps(openings, center, size.Y, screen.X - overlayX) : 1;
                foreach (var gap in gaps[..count])
                foreach (var window in openings[..windows])
                {
                    float from = Math.Max(16, gap.X);
                    float left = right ? edge + from : edge - gap.Y;
                    float end = right ? edge + gap.Y : edge - from;
                    if (checkOverlay)
                    {
                        left = Math.Max(left, window.X + overlayX);
                        end = Math.Min(end, window.Y + overlayX);
                    }
                    float zoom = Math.Min(1, (end - left) / size.X);
                    if (zoom < .68f) continue;
                    float x = Math.Clamp(target, left, Math.Max(left, end - size.X * zoom));
                    float cost = delta + Math.Abs(x - target) + (right ? 0 : screen.Y * .22f) + (1 - zoom) * screen.Y;
                    if (cost >= best) continue;
                    var candidate = new Rect2(new Vector2(x, center - size.Y * zoom / 2), size * zoom);
                    if (!Free(field, candidate.Grow(10))) continue;
                    best = cost;
                    choice = candidate;
                }
            }
        }
        if (choice == preferred) return;
        item.Node.Scale = Vector2.One * (choice.Size.X / size.X);
        item.Arrange(screen, choice.GetCenter());
    }

    private static bool Free(PlayField field, Rect2 box)
    {
        var hud = field.Widgets;
        foreach (var other in hud.Items)
        {
            if (!other.Enabled || other == hud.Difference || other == hud.HitError) continue;
            if (box.Intersects(other.Kind == "Health" ? field.HealthBounds(other) : other.Bounds)) return false;
        }
        return true;
    }
}
