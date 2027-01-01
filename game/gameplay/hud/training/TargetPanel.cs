using Godot;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Gameplay;

public partial class TargetPanel : TrainingPanel
{
    private TrainingTarget target;
    private double ceiling;
    private string threshold = "", maximum = "", margin = "";
    protected override int IntervalMs => 0;

    protected override bool Refresh(PlayFrame? frame, int keys, bool reset)
    {
        var next = frame?.Target ?? new TrainingTarget(TargetSource.Personal, .98);
        double possible = frame?.MaximumAccuracy ?? .9927;
        if (!reset && next == target && possible == ceiling) return false;
        target = next;
        ceiling = possible;
        threshold = target.Active ? Percent(target.Accuracy) : "—";
        maximum = Percent(ceiling);
        margin = !target.Active || target.Invalid ? "—" :
            ((ceiling - target.Accuracy) * 100).ToString("+0.00;-0.00;0.00", Culture);
        return true;
    }

    public override void _Draw()
    {
        Color ink = target.Invalid || target.Active && ceiling < target.Accuracy ? Rose : Accent;
        Legend(target.Source switch
        {
            TargetSource.Dan => "hud.dan_target", TargetSource.Challenge => "hud.challenge_target",
            _ => "hud.target_acc"
        }, 12, 23, 126, Soft);
        Text("MAX", 151, 23, 105, 16, Soft);
        Legend(target.Invalid ? "hud.invalid" : "hud.margin", 258, 23, 134, ink, HorizontalAlignment.Right);
        Text(threshold, 12, 58, 133, 27, Paper);
        Text(maximum, 151, 58, 120, 27, Paper);
        Text(margin, 268, 58, 124, 30, ink, HorizontalAlignment.Right);
        DrawRect(new Rect2(12, 69, 380, 4), Rail);
        DrawRect(new Rect2(12, 69, 380 * (float)ceiling, 4), ink);
        if (target.Active)
        {
            float x = 12 + 380 * (float)target.Accuracy;
            DrawLine(new(x, 64), new(x, 78), Paper, 3);
        }
    }
}
