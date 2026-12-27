namespace YokkoNeko.Core.Play;

// A read-only view of the inputs prepared for one round. Generated presses
// already use chart time. Only source recordings can supply extra sample frames.
public readonly struct ReplayTimeline
{
    private readonly PlayInput[] inputs;
    private readonly StableFrameClock samples;
    public ReadOnlySpan<PlayInput> Inputs => inputs;
    public double OffsetMs { get; }

    public ReplayTimeline(PlayInput[] chartInputs) : this(chartInputs, default, 0) { }

    internal ReplayTimeline(PlayInput[] inputs, StableFrameClock samples, double offsetMs)
    {
        this.inputs = inputs;
        this.samples = samples;
        OffsetMs = offsetMs;
    }

    private int Count => samples.Sampled ? samples.Times.Length : Inputs.Length;
    private double TimeAt(int index) => (samples.Sampled ? samples.Times[index] : inputs[index].TimeMs) + OffsetMs;
    public double LastFrameMs => Count == 0 ? 0 : TimeAt(Count - 1);

    // Use a strict neighbour in chart time. All edges of a chord form one frame.
    public double AdjacentFrame(double chartTimeMs, bool forward)
    {
        int count = Count;
        if (count == 0) return chartTimeMs;
        int lo = 0, hi = count;
        while (lo < hi)
        {
            int mid = lo + (hi - lo) / 2;
            double at = TimeAt(mid);
            if (forward ? at <= chartTimeMs : at < chartTimeMs) lo = mid + 1;
            else hi = mid;
        }
        return TimeAt(Math.Clamp(forward ? lo : lo - 1, 0, count - 1));
    }
}
