using System;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// Keep key glyphs below the storyboard and HUD. Each lane only changes tint
// on a receptor edge, even when the notes move at 1000 FPS.
internal sealed class LaneCaptions : IDisposable
{
    private Rid[] items = [];
    private float left, width, baseline;
    private int lit;

    // A pixel-density change can invalidate glyphs without changing logical size.
    public void Invalidate() => width = -1;

    public void Draw(CanvasItem field, Font font, string[] names, PlayFrame frame, Color ink,
        float x, float w, float y, bool covered)
    {
        bool outline = frame.Chart.Timing.NeedsVisibilityIndex;
        // Moving masks and reverse notes need the original inline draw order.
        bool retain = !covered && !outline;
        if (items.Length != 0 && (!retain || items.Length != names.Length)) Dispose();
        bool layout = items.Length == 0 || left != x || width != w || baseline != y;
        if (layout)
        {
            left = x;
            width = w;
            baseline = y;
            if (retain && items.Length == 0) items = new Rid[names.Length];
        }
        var parent = layout ? field.GetCanvasItem() : default;
        int next = 0;
        for (int i = 0; i < names.Length; i++)
        {
            bool down = frame.ReceptorLit(i);
            if (down) next |= 1 << i;
            if (!layout && down == ((lit & (1 << i)) != 0)) continue;
            bool disc = frame.Chart.Bms.IsScratch(i);
            Color color = down && !disc ? ink : Colors.White;
            if (layout)
            {
                var target = retain ? ResetLane(i, parent) : parent;
                int size = names[i].Length <= 3 ? 35 : names[i].Length <= 5 ? 23 : 16;
                if (disc || names.Length > 8) size = Math.Min(size, Math.Clamp((int)(w * .35f), 12, 27));
                var position = new Vector2(x + i * w, y);
                if (!down && outline)
                    font.DrawStringOutline(target, position, names[i], HorizontalAlignment.Center, w, size, 3, ink);
                font.DrawString(target, position, names[i], HorizontalAlignment.Center, w, size, retain ? Colors.White : color);
            }
            if (retain) RenderingServer.CanvasItemSetSelfModulate(items[i], color);
        }
        lit = next;
    }

    private Rid ResetLane(int lane, Rid parent)
    {
        ref var item = ref items[lane];
        if (item.IsValid) RenderingServer.CanvasItemClear(item);
        else
        {
            item = RenderingServer.CanvasItemCreate();
            RenderingServer.CanvasItemSetParent(item, parent);
            RenderingServer.CanvasItemSetDrawIndex(item, -1);
        }
        return item;
    }

    public void Dispose()
    {
        foreach (var item in items)
            if (item.IsValid) RenderingServer.FreeRid(item);
        items = [];
        lit = 0;
    }
}
