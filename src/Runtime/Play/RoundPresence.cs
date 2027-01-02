namespace YokkoNeko.Runtime.Play;

public enum PlayMode { Play, Practice, Dan, Replay, Auto, Cinema }

// Only public display data crosses the boundary. A running judge belongs to the driver.
public sealed record RoundPresence(string Title, string Artist, string Difficulty, string Layout,
    string Mods, PlayMode Mode, bool Paused, bool Results, bool Failed, double? Accuracy, int Combo,
    double PositionMs, double StartMs, double EndMs, double Rate, bool DynamicRate)
{
    public static RoundPresence Capture(PlaySession play, PlayFrame? frame, string title, string artist,
        string difficulty, string layout, bool results, bool stopped)
    {
        var score = frame?.Result ?? play.Judge.Result;
        var mode = play.Replay != null ? PlayMode.Replay : play.Mods.IsCinema ? PlayMode.Cinema :
            play.Mods.IsAutomation || play.HasCustomAutoplay ? PlayMode.Auto : play.Dan != null ? PlayMode.Dan :
            play.IsPractice ? PlayMode.Practice : PlayMode.Play;
        var range = play.Plan.Practice;
        return new(title, artist, difficulty, layout, string.Join("", play.Mods.Acronyms), mode,
            stopped && !results, results, frame?.Failed ?? play.Judge.Failed,
            score.Judged == 0 ? null : score.Accuracy, results ? score.MaxCombo : score.Combo,
            frame?.PositionMs ?? play.PausedTimeMs, range?.StartMs ?? 0,
            range?.EndMs ?? (play.HasRecordedInput ? play.ReplayEndMs : play.TrackEndMs),
            frame?.Rate ?? play.Rate, play.Mods.HasDynamicRate);
    }
}
