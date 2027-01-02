using System;
using System.Globalization;
using Godot;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

// The rail is the normal head window. Tails and scratches map their own
// boundaries onto it, while the number always shows the original chart error.
public partial class HitErrorBar : Control
{
    internal const float MarksHeight = 40;
    private const float Inset = 5;
    private float railY;
    private HitErrorMarks marks = null!;
    private Color[]? palette;
    private int revision;
    private double now, lastReading = double.NaN;
    private JudgementRules? rules;
    private HitErrorScale axis;
    private HitTiming? reading;
    private bool showMs;
    private Label latest = null!;
    private float vertical = 1;
    internal Vector2 DesignSize { get; private set; }
    internal bool ShowsMilliseconds => showMs;
    internal bool HasScale => axis.Bands > 0;

    internal void SetPalette(Color[]? colors)
    {
        if (palette == colors) return;
        palette = colors;
        marks.QueueRedraw();
        if (showMs) UpdateReading();
        QueueRedraw();
    }

    internal Color GradeInk(Grade grade) => palette?[(int)grade] ?? PlayCounters.GradeColor(grade);

    public override void _Ready()
    {
        marks = GetNode<HitErrorMarks>("Marks");
        latest = GetNode<Label>("Latest");
        // A layout copy can inherit the source's currently visible label.
        ClearReading();
        DesignSize = Size;
        Fit(DesignSize);
    }

    internal void ShowMilliseconds(bool enabled)
    {
        if (showMs == enabled) return;
        showMs = enabled;
        if (enabled) UpdateReading();
        else ClearReading();
    }

    private void ClearReading()
    {
        latest.Hide();
        latest.Text = "";
        lastReading = double.NaN;
    }

    // A short gap can give up the unused reading row, then shorten the
    // ticks. Keep the horizontal timing resolution independent of their height.
    internal void Fit(Vector2 size)
    {
        Size = size;
        vertical = Math.Clamp(size.Y / (showMs ? DesignSize.Y : MarksHeight), .4f, 1);
        railY = 23 * vertical;
        marks.Fit(this, vertical, Inset, railY);
        latest.Scale = Vector2.One * vertical;
        latest.Position = new(latest.Position.X, 38 * vertical);
        QueueRedraw();
    }

    internal void Present(PlayFrame frame, bool reset)
    {
        double time = frame.JudgementTimeMs;
        int added = frame.TimingCount - revision;
        if (reset || time < now || rules != frame.Rules || added < 0 || added >= HitTimings.Capacity)
            UpdateMarks(frame.Rules, frame.RecentTimings, time);
        else if (added > 0)
            Append(frame.RecentTimings[^added..], time);
        else if (time > now && marks.Active)
        {
            now = time;
            marks.Advance(time);
            if (showMs && reading is { } last && time - last.TimeMs > 1100) UpdateReading();
        }
        revision = frame.TimingCount;
    }

    internal void UpdateMarks(JudgementRules current, ReadOnlySpan<HitTiming> hits, double time)
    {
        if (rules != current)
        {
            rules = current;
            axis = new(current);
            QueueRedraw();
        }
        marks.Reset();
        Append(hits, time);
    }

    private void Append(ReadOnlySpan<HitTiming> hits, double time)
    {
        now = time;
        reading = hits.IsEmpty ? null : hits[^1];
        marks.Append(axis, hits);
        marks.Advance(time);
        if (showMs) UpdateReading();
    }

    private void UpdateReading()
    {
        if (reading is not { } hit || now - hit.TimeMs >= 1500)
        {
            reading = null;
            latest.Hide();
            return;
        }
        latest.Show();
        float alpha = (float)Math.Clamp((1500 - (now - hit.TimeMs)) / 400, 0, 1);
        latest.SelfModulate = new(GradeInk(hit.Grade), alpha);
        double ms = Math.Round(hit.ErrorMs, 1);
        if (ms != lastReading)
        {
            lastReading = ms;
            latest.Text = string.Create(CultureInfo.InvariantCulture, $"{ms:+0.0;-0.0;0.0} ms");
        }
    }

    public override void _Draw()
    {
        if (!HasScale || Size.X <= 2 * Inset) return;
        float center = Size.X / 2, half = center - Inset;
        float height = Math.Max(1.5f, 2.2f * vertical);
        float top = railY - height / 2;

        // Fade only the miss range. The solid bands keep their exact timing boundaries.
        var miss = new Color(GradeInk(Grade.Miss), .78f);
        var clear = new Color(miss, 0);
        float outerLeft = Inset, outerRight = Size.X - Inset;
        for (int i = axis.Bands - 1; i >= 0; i--)
        {
            float left = (float)(center + axis.Boundary(i, true) * half);
            float right = (float)(center + axis.Boundary(i, false) * half);
            if (i == axis.Bands - 1)
            {
                if (left > outerLeft)
                    DrawPolylineColors([new(outerLeft, railY), new(left, railY)], [clear, miss], height);
                if (right < outerRight)
                    DrawPolylineColors([new(right, railY), new(outerRight, railY)], [miss, clear], height);
            }
            DrawRect(new(left, top, right - left, height), GradeInk((Grade)i));
        }
    }
}
