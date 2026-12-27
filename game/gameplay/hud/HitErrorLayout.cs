using System;
using Godot;

namespace YokkoNeko.Gameplay;

// Run only during HUD layout. All obstacles are in the field's safe-area
// coordinates, including the transformed stage and the skin's gauge artwork.
internal static class HitErrorLayout
{
    private const float Gap = 3, SideGap = 24;

    public static void Arrange(HitErrorBar bar, PlayField field, PlayArea area, float travel,
        StageClearance? skin, BmsHud? deck)
    {
        var hud = field.Widgets;
        var item = hud.HitError;
        if (!item.Anchored || !item.Enabled)
        {
            bar.Fit(bar.DesignSize);
            item.Arrange(field.Size, null);
            return;
        }

        Span<Rect2> obstacles = stackalloc Rect2[hud.Items.Count + 4];
        int count = 0;
        foreach (var other in hud.Items)
        {
            if (other == item || !other.Enabled || !other.Bounds.HasArea()) continue;
            var bounds = other.Bounds;
            if (other.Artwork && deck != null && hud.Progress.Placements.Contains(other)) bounds = deck.ProgressBounds(other);
            if (other.Artwork && deck == null && hud.Health.Placements.Contains(other)) bounds = field.HealthBounds(other);
            obstacles[count++] = bounds;
        }
        if (deck != null)
        {
            var display = deck.DisplayBounds;
            var readouts = deck.ReadoutBounds;
            if (display.HasArea()) obstacles[count++] = display;
            if (readouts.HasArea()) obstacles[count++] = readouts;
        }
        if (skin != null)
        {
            var clip = new Rect2(0, area.Bounds.Position.Y, field.Size.X, area.Bounds.Size.Y);
            foreach (var cover in (ReadOnlySpan<Rect2>)[skin.Top(field), skin.Bottom(field)])
            {
                if (!cover.HasArea()) continue;
                var mapped = new Rect2(area.Map(cover.Position), cover.Size * area.Surface.Scale);
                if (mapped.Intersects(clip)) obstacles[count++] = mapped.Intersection(clip);
            }
        }
        obstacles = obstacles[..count];
        obstacles.Sort(static (a, b) => a.Position.Y.CompareTo(b.Position.Y));

        bool reverse = skin != null && field.Mode.UpsideDown;
        float line = area.Map(new(0, reverse ? field.Size.Y - travel : travel)).Y;
        float edge = area.Map(new(0, skin?.KeyEdge(field) ?? travel + DefaultStage.KeyBottom)).Y;
        edge = Math.Clamp(edge, area.Bounds.Position.Y, area.Bounds.End.Y);
        var box = Place(field, area, line, edge, reverse, bar.DesignSize, item.Scale,
            bar.ShowsMilliseconds, skin, obstacles);
        bar.Fit(box.Size / item.Scale);
        item.Arrange(field.Size, box.GetCenter());
    }

    private static Rect2 Place(PlayField field, PlayArea area, float line, float edge, bool reverse,
        Vector2 design, float zoom, bool reading, StageClearance? skin, ReadOnlySpan<Rect2> obstacles)
    {
        var screen = field.Size;
        var lanes = area.Bounds;
        float center = lanes.GetCenter().X;
        float width = Math.Clamp(lanes.Size.X * .84f, 200, design.X) * zoom;
        width = Math.Min(width, Math.Max(1, screen.X - 2 * Gap));
        float height = design.Y * zoom;
        float minimum = (reading ? 44 : 16) * zoom;
        float start = reverse ? 0 : edge, end = reverse ? edge : screen.Y;
        float inset = height / 2 + 6;
        float distance = reverse ? edge - lanes.Position.Y : lanes.End.Y - edge;
        float preferred = edge + (reverse ? -1 : 1) * Math.Clamp(distance - inset, inset, Math.Max(inset, 88));

        // Try the exit side of the receptors first, including any clear space
        // just beyond a reduced play area. If a widget clips an end, fit the
        // widest symmetric span that clears its inner edge.
        float available = Math.Min(width, 2 * Math.Min(center, screen.X - center));
        float minimumWidth = Math.Min(184 * zoom, width);
        if (available < minimumWidth) available = width;
        Rect2 centered = default;
        float best = float.PositiveInfinity;
        for (int i = 0; i <= obstacles.Length && end - start >= minimum + 2 * Gap; i++)
        {
            float w = available;
            if (i < obstacles.Length)
            {
                var obstacle = obstacles[i];
                if (obstacle.End.Y <= start || obstacle.Position.Y >= end) continue;
                w = 2 * (Math.Max(obstacle.Position.X - center, center - obstacle.End.X) - Gap);
                if (w < minimumWidth || w >= available) continue;
            }
            float x = Math.Clamp(center - w / 2, 0, screen.X - w);
            var slot = Nearest(obstacles, x, w, start, end, preferred, height, minimum);
            if (!slot.HasArea()) continue;
            float ratio = Math.Clamp(slot.Size.Y / height, .76f, 1);
            float span = Math.Min(w, Math.Max(200 * zoom, w * ratio));
            float cost = Math.Abs(slot.GetCenter().Y - preferred) + height - slot.Size.Y + (width - span) * .3f;
            if (cost >= best) continue;
            best = cost;
            centered = new(slot.Position.X + (w - span) / 2, slot.Position.Y, span, slot.Size.Y);
        }
        if (centered.HasArea()) return centered;

        // With a full-height deck, stay close to the hit line. A narrow side
        // with enough room is better than the middle of a distant empty panel.
        float sideHeight = (reading ? design.Y : 40) * zoom;
        float margin = Math.Min(sideHeight / 2 + 16, screen.Y / 2);
        float target = Math.Clamp(line + (reverse ? -1 : 1) * 26, margin, screen.Y - margin);
        float minSpan = Math.Min(184 * zoom, Math.Max(144, 128 * zoom));
        Rect2 side = default;
        for (int direction = 1; direction >= -1; direction -= 2)
        {
            float border = direction > 0 ? lanes.End.X : lanes.Position.X;
            float room = (direction > 0 ? screen.X - border : border) - 12;
            if (room < SideGap + minSpan) continue;
            var art = skin?.Side(field, area, direction > 0) ?? default;
            var candidate = SideSlot(obstacles, art, border, direction, room, screen, target,
                new(Math.Min(344 * zoom, width), sideHeight), new(minSpan, minimum), ref best);
            if (candidate.HasArea()) side = candidate;
        }
        if (side.HasArea()) return side;

        // Edge-to-edge lanes leave no side panel. Use a thin strip at the
        // approach edge, away from the keys and any progress meter.
        float left = Math.Clamp(center - width / 2, 0, screen.X - width);
        float compact = (reading ? 50 : 24) * zoom;
        float at = reverse ? screen.Y - compact / 2 - 12 : compact / 2 + 12;
        var fallback = Nearest(obstacles, left, width, 0, screen.Y, at, compact, minimum);
        return fallback.HasArea() ? fallback : new(left, at - compact / 2, width, compact);
    }

    private static Rect2 SideSlot(ReadOnlySpan<Rect2> obstacles, StageBorder.Projection art,
        float border, int direction, float room, Vector2 screen, float target, Vector2 size,
        Vector2 minimum, ref float best)
    {
        Span<float> offsets = stackalloc float[obstacles.Length + 1];
        int count = 0;
        offsets[count++] = SideGap;
        foreach (var obstacle in obstacles)
        {
            float beyond = (direction > 0 ? obstacle.End.X - border : border - obstacle.Position.X) + Gap;
            if (beyond > SideGap && beyond + minimum.X <= room) offsets[count++] = beyond;
        }

        Rect2 result = default;
        Span<Vector2> gaps = stackalloc Vector2[StageBorder.MaxGaps];
        Span<float> centers = stackalloc float[StageBorder.MaxCenters];
        int rows = art.Centers(centers, target, size.Y, screen.Y);
        for (int row = 0; row <= rows; row++)
        {
            // Only allow the illustrated background if no clear slot fits.
            bool unrestricted = row == rows;
            if (unrestricted && result.HasArea()) break;
            float y = unrestricted ? target : centers[row];
            float penalty = unrestricted && rows > 0 ? screen.X + screen.Y : 0;
            if (penalty + Math.Abs(y - target) + SideGap >= best) continue;
            float top = unrestricted ? 0 : Math.Max(0, y - size.Y / 2 - Gap);
            float bottom = unrestricted ? screen.Y : Math.Min(screen.Y, y + size.Y / 2 + Gap);
            gaps[0] = new(0, room);
            int slots = unrestricted ? 1 : art.Gaps(gaps, y, size.Y, room);
            foreach (var gap in gaps[..slots])
            foreach (float start in offsets[..count])
            {
                float offset = Math.Max(gap.X, start);
                float width = Math.Min(gap.Y - offset, size.X);
                if (width < minimum.X) continue;
                float x = direction > 0 ? border + offset : border - offset - width;
                var slot = Nearest(obstacles, x, width, top, bottom, y, size.Y, minimum.Y);
                if (!slot.HasArea()) continue;
                float cost = penalty + Math.Abs(slot.GetCenter().Y - target) + offset
                    + (size.X - width) * .3f + size.Y - slot.Size.Y;
                if (cost < best) (result, best) = (slot, cost);
            }
        }
        return result;
    }

    // Subtract every intersecting HUD interval in top-to-bottom order. Pick
    // the closest usable gap, preferring a full-size bar over a tiny sliver.
    private static Rect2 Nearest(ReadOnlySpan<Rect2> obstacles, float x, float width,
        float start, float end, float preferred, float height, float minimum)
    {
        Rect2 result = default;
        float best = float.PositiveInfinity;
        for (int i = 0; i <= obstacles.Length && start < end; i++)
        {
            var next = i < obstacles.Length ? obstacles[i] : new Rect2(x, end, width, 0);
            if (next.Position.X >= x + width + Gap || next.End.X <= x - Gap || next.End.Y < start) continue;
            float limit = Math.Min(end, next.Position.Y);
            float h = Math.Min(height, limit - start - 2 * Gap);
            if (h >= minimum)
            {
                float y = Math.Clamp(preferred - h / 2, start + Gap, Math.Max(start + Gap, limit - Gap - h));
                float cost = Math.Abs(y + h / 2 - preferred) + height - h;
                if (cost < best) (best, result) = (cost, new(x, y, width, h));
            }
            start = Math.Max(start, next.End.Y);
        }
        return result;
    }
}
