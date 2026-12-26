using System;
using System.Diagnostics;
using Godot;
using YokkoNeko.Bridge;

namespace YokkoNeko.Pages.Settings;

// One shared time axis across lanes. Freeze on the last up so a short burst
// stays visible when the player stops to inspect it.
public partial class PressTrace : Control
{
    private KeyProbeBridge? source;
    private long drawn;
    private int lane;
    private int rangeMs = 1000;
    private bool rapid;
    private static readonly Color Track = new("edf3ff"), Tick = new("d6e3fa"),
        Stroke = new("426ff0"), Active = new("ff498b"), Repeat = new("008a78");

    public void Bind(KeyProbeBridge bridge, int index)
    {
        source = bridge;
        lane = index;
        QueueRedraw();
    }

    public void SetRange(int milliseconds, bool showRepeats)
    {
        rangeMs = Math.Max(1, milliseconds);
        rapid = showRepeats;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (source != null && drawn != source.TraceEnd && IsVisibleInTree()) QueueRedraw();
    }

    public override void _Draw()
    {
        float height = Math.Min(30, Size.Y - 2);
        float y = (Size.Y - height) / 2;
        float width = Size.X;
        DrawRect(new(0, y, width, height), Track);
        for (int i = 1; i < 10; i++)
        {
            float x = width * i / 10;
            DrawLine(new(x, y), new(x, y + height), Tick, i == 5 ? 2 : 1);
        }
        drawn = source?.TraceEnd ?? 0;
        if (width < 2 || source?.Session is not { } probe || !IsVisibleInTree()) return;
        var history = probe.Lane(lane);
        long end = drawn;
        float scale = width * 1000 / (Stopwatch.Frequency * rangeMs);
        for (int i = 0; i < history.Stored; i++)
        {
            var stroke = history.Recent(i);
            bool held = stroke.End < 0;
            float right = held ? width : width - (end - stroke.End) * scale;
            if (right <= 0) break;
            float left = Math.Clamp(width - (end - stroke.Start) * scale, 0, width - 2);
            DrawRect(new(left, y + 4, Math.Max(2, right - left), height - 8), held ? Active : Stroke);
            if (rapid && i + 1 < history.Stored && end - stroke.Start <= rangeMs * Stopwatch.Frequency / 1000 &&
                probe.Exercises.IsRepeat(stroke.Start - history.Recent(i + 1).End))
                DrawRect(new(left, y, 2, height), Repeat);
        }
    }
}
