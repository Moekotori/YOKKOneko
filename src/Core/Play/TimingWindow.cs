namespace YokkoNeko.Core.Play;

// The rail retains chart milliseconds. Training readouts use real playing
// milliseconds at each input's original rate, even across a speed change.
public sealed class TimingWindow
{
    private readonly TimingDistribution[] lanes = new TimingDistribution[PlayChart.MaxLanes];
    public TimingDistribution All { get; } = new();
    public TimingDistribution Tails { get; } = new();
    public TimingDistribution Lane(int index) => lanes[index];

    public TimingWindow()
    {
        for (int i = 0; i < lanes.Length; i++) lanes[i] = new();
    }

    public void Update(ReadOnlySpan<HitTiming> marks)
    {
        All.Clear();
        Tails.Clear();
        foreach (var lane in lanes) lane.Clear();
        foreach (ref readonly var mark in marks)
        {
            if (mark.Grade == Grade.Miss) continue;
            All.Sample(mark.PlaybackErrorMs);
            lanes[mark.Lane].Sample(mark.PlaybackErrorMs);
            if (mark.Edge == TimingEdge.Tail) Tails.Sample(mark.PlaybackErrorMs);
        }
    }
}
