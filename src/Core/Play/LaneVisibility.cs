namespace YokkoNeko.Core.Play;

// Most lanes settle in order. Only closest-note selection needs this additional view.
public readonly struct LaneVisibility
{
    private readonly int[]? settled;
    private readonly int revision, sustain;

    internal LaneVisibility(int[] settled, int revision, int sustain) =>
        (this.settled, this.revision, this.sustain) = (settled, revision, sustain);

    public bool Hidden(int index)
    {
        if (settled == null || index == sustain) return false;
        int order = settled[index];
        return order > 0 && order <= revision;
    }

    public bool HeldAhead(int index) => settled != null && index == sustain;
}
