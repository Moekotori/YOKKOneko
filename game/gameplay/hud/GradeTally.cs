using System.Globalization;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// The rules already provide the grade names and counts. Skip unused grades
// entirely, and only reformat counters which changed.
public partial class GradeTally : Control
{
    private readonly string[] names = new string[6], counts = new string[6];
    private readonly int[] hits = new int[6];
    private int rows;
    private static readonly Color Shadow = new("071328da");

    public void Sample()
    {
        string[] labels = ["MAX", "300", "200", "100", "50", "MISS"];
        string[] values = ["293", "24", "3", "1", "0", "2"];
        labels.CopyTo(names, 0);
        values.CopyTo(counts, 0);
        rows = labels.Length;
        QueueRedraw();
    }

    internal void Present(PlayFrame frame, bool reset)
    {
        if (reset) rows = 0;
        for (int i = 0; i < names.Length; i++)
        {
            if (reset)
            {
                names[i] = frame.Rules.GradeName((Grade)i);
                if (names[i].Length > 0) rows++;
            }
            int total = frame.Result.Hits((Grade)i);
            if (!reset && total == hits[i]) continue;
            hits[i] = total;
            counts[i] = total.ToString(CultureInfo.InvariantCulture);
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (rows == 0) return;
        var font = GetThemeDefaultFont();
        float y = (Size.Y - rows * 42) / 2 + 31;
        for (int i = 0; i < names.Length; i++)
        {
            if (names[i].Length == 0) continue;
            var color = PlayCounters.GradeColor((Grade)i);
            DrawStringOutline(font, new(0, y), names[i], HorizontalAlignment.Left, 178, 25, 5, Shadow);
            DrawString(font, new(0, y), names[i], HorizontalAlignment.Left, 178, 25, color);
            DrawStringOutline(font, new(180, y), counts[i], HorizontalAlignment.Right, 110, 28, 5, Shadow);
            DrawString(font, new(180, y), counts[i], HorizontalAlignment.Right, 110, 28, Colors.White);
            y += 42;
        }
    }
}
