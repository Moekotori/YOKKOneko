using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Runtime.Play;

public readonly record struct LaneFrame(int First, int HeldEnd, bool Down, bool Holding,
    double PressMs, double HitMs, LaneVisibility Visibility, Grade HitGrade);

// Reused until the next explicit request from the view. Input wakeups never write
// here. Scroll projection and published storyboard evaluation belong to the reader.
public sealed class PlayFrame
{
    private readonly LaneFrame[] lanes = new LaneFrame[PlayChart.MaxLanes];
    private int pressesSinceFrame, lit;
    public PlayChart Chart { get; }
    public ManiaModSet Mods { get; }
    public JudgementRules Rules { get; }
    public ScrollView Scroll { get; }
    public StoryboardPlayer? Storyboard { get; }
    public bool HasRecordedInput { get; }
    public bool Finished { get; private set; }
    public double JudgementTimeMs { get; private set; }
    public double DisplayTimeMs { get; private set; }
    public double CountdownMs { get; private set; }
    public int ResumeLeadMs { get; }
    public double Rate { get; private set; }
    public Result Result { get; private set; }
    public int Score { get; private set; }
    public bool ShowHealth { get; }
    public double Health { get; private set; }
    public int Lives { get; private set; }
    public string LastName { get; private set; } = "";
    public Grade LastGrade { get; private set; }
    public double LastHitMs { get; private set; }
    public TimingSample Timing { get; internal set; }
    public ref readonly LaneFrame Lane(int lane) => ref lanes[lane];

    // A down/up pair between draws gets one lit receptor without extending
    // the actual key state, hold judgement or recorded input.
    public bool ReceptorLit(int lane) => (lit & (1 << lane)) != 0;

    // A late release clears a held light, but a new tap must survive this draw.
    internal void LatchReceptors(int down, int presses)
    {
        pressesSinceFrame |= presses;
        lit = down | pressesSinceFrame;
    }

    internal PlayFrame(PlaySession play)
    {
        Chart = play.Chart;
        ResumeLeadMs = play.ResumeLeadMs;
        Mods = play.Mods;
        Rules = play.Judge.Rules;
        Scroll = play.Scroll;
        Storyboard = play.Storyboard;
        HasRecordedInput = play.HasRecordedInput;
        ShowHealth = play.Judge.Health.Enabled;
    }

    internal void Publish(PlaySession play, ReadOnlySpan<double> presses, int newPresses = 0, bool nextFrame = true)
    {
        // A touch or controller command can publish again before the same draw.
        if (nextFrame) pressesSinceFrame = 0;
        pressesSinceFrame |= newPresses;
        lit = pressesSinceFrame;
        var judge = play.Judge;
        if (Result != judge.Result) Score = judge.Score;
        Result = judge.Result;
        Finished = play.Finished;
        JudgementTimeMs = judge.TimeMs;
        DisplayTimeMs = play.DisplayTimeMs;
        CountdownMs = play.CountdownMs;
        Rate = play.Rate;
        Health = judge.Health.Value;
        Lives = judge.Health.Lives;
        LastName = judge.LastName;
        LastGrade = judge.LastGrade;
        LastHitMs = judge.LastHitMs;
        for (int lane = 0; lane < Chart.Keys; lane++)
        {
            bool down = play.IsDown(lane);
            if (down) lit |= 1 << lane;
            lanes[lane] = new(Chart.Lane(lane).Length - judge.Remaining(lane).Length, judge.HeldEndIndex(lane),
                down, judge.Holding(lane), presses[lane], play.LastPressHit(lane), judge.Visibility(lane),
                play.LastPressGrade(lane));
        }
        Storyboard?.Publish();
    }
}
