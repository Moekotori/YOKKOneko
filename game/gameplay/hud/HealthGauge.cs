using System;
using System.Linq;
using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

public partial class HealthGauge : Control
{
    private static readonly Color Low = new("ff9999");
    private static readonly string[] Percent = Enumerable.Range(0, 101).Select(n => $"{n}%").ToArray();
    private Label title = null!, value = null!;
    private ProgressBar bar = null!;
    private O2Pills pills = null!;
    private double last = -1;
    private int displayed = -1;

    public override void _Ready()
    {
        title = GetNode<Label>("HP");
        value = GetNode<Label>("Value");
        bar = GetNode<ProgressBar>("Bar");
        pills = GetNode<O2Pills>("Pills");
    }

    internal void Present(PlayFrame frame)
    {
        pills.Present(frame);
        SetHealth(frame.Health);
    }

    internal void SetHealth(double health)
    {
        if (health == last) return;
        bar.SetValueNoSignal(health);
        int number = (int)Math.Round(Math.Clamp(health, 0, 1) * 100);
        if (number != displayed)
        {
            displayed = number;
            value.Text = Percent[number];
        }
        if (last < 0 || (last < .3) != (health < .3))
            title.SelfModulate = bar.SelfModulate = value.SelfModulate = health < .3 ? Low : Colors.White;
        last = health;
    }
}
