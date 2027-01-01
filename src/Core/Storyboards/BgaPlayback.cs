namespace YokkoNeko.Core.Storyboards;

// Old AVI headers refer to frame numbers, while the decoder takes milliseconds.
// Convert using the first source frame's duration, independently of the game FPS.
public readonly record struct BgaPlayback(double FrameRate = 0, int FirstFrame = 0, double SeekMs = 0,
    bool HoldLast = false)
{
    public bool RequiresFrameDuration => FrameRate > 0 || FirstFrame != 0;

    public double Position(double elapsed, double frameMs, double durationMs, bool loop)
    {
        double time = FrameRate > 0 ? elapsed * (FrameRate * frameMs / 1000) : elapsed;
        time += FirstFrame * frameMs + SeekMs;
        if (durationMs <= 0 || time < durationMs) return time;
        if (loop) return time % durationMs;
        return HoldLast ? Math.Max(0, durationMs - .01) : time;
    }
}
