using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// Anchored to the health widget, including its visibility, scale and position.
public partial class O2Pills : Control
{
    private static readonly Color Full = new("78f6de"), Dark = new("0e1827dc"), Empty = new("697589");
    private int amount = -1, streak = -1, jam = -1, points = -1;
    private string jamLabel = "";
    private string label = "";

    internal void Present(PlayFrame frame)
    {
        if (amount == frame.Pills && frame.CoolStreak == streak && frame.JamCombo == jam && frame.JamPoints == points) return;
        if (jam != frame.JamCombo)
        {
            jam = frame.JamCombo;
            jamLabel = $"JAM {jam}";
        }
        points = frame.JamPoints;
        amount = frame.Pills;
        streak = frame.CoolStreak;
        Visible = amount >= 0;
        if (!Visible) return;
        label = $"COOL {streak}/{O2JamState.CoolTarget}";
        QueueRedraw();
    }

    public override void _Draw()
    {
        for (int i = 0; i < O2JamState.Capacity; i++)
        {
            Vector2 a = new(10 + 29 * i, 20), b = a + new Vector2(9, -9);
            Capsule(a, b, Dark, 8);
            Capsule(a, b, amount > i ? Full : Empty, 5);
        }
        Font font = GetThemeDefaultFont();
        DrawStringOutline(font, new(152, 21), label, HorizontalAlignment.Left, 98, 16, 5, Dark);
        DrawString(font, new(152, 21), label, HorizontalAlignment.Left, 98, 16, Colors.White);
        DrawStringOutline(font, new(250, 21), jamLabel, HorizontalAlignment.Right, 90, 16, 5, Dark);
        DrawString(font, new(250, 21), jamLabel, HorizontalAlignment.Right, 90, 16, Full);
        DrawRect(new Rect2(4, 29, 336, 5), Dark);
        DrawRect(new Rect2(5, 30, 334f * points / O2JamState.JamTarget, 3), Full);
    }

    private void Capsule(Vector2 a, Vector2 b, Color color, float radius)
    {
        DrawLine(a, b, color, radius * 2, true);
        DrawCircle(a, radius, color, antialiased: true);
        DrawCircle(b, radius, color, antialiased: true);
    }
}
