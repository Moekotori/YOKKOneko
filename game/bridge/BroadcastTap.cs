using System.Diagnostics;
using YokkoNeko.Library;
using YokkoNeko.Runtime.Broadcast;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Bridge;

// Main-thread boundary. A new generation also separates seek and resume
// snapshots so clients can safely reset their edge and timing cursors.
internal sealed class BroadcastTap
{
    internal LiveFeed? Feed { get; set; }
    private long last;

    internal void Begin(IndexedChart chart, PlayFrame frame, bool paused)
    {
        if (Feed == null) return;
        var info = chart.Metadata;
        Feed.Begin(new(SongCatalog.Title(info), SongCatalog.Artist(info), info.Difficulty,
            string.Join(" ", frame.Mods.DisplayLabels), frame.Rules.Label));
        Feed.Publish(paused ? "paused" : "playing", frame);
        last = Stopwatch.GetTimestamp();
    }

    internal void Update(PlayFrame frame, long timestamp)
    {
        if (Feed == null || timestamp - last < Stopwatch.Frequency / 60) return;
        last = timestamp;
        Feed.Publish("playing", frame);
    }

    internal void Transition(string destination, PlayFrame? lastFrame)
    {
        if (Feed == null) return;
        if (destination is "select" or "error") Feed.Publish("idle");
        else if (lastFrame != null && destination is "paused" or "results") Feed.Publish(destination, lastFrame);
        else if (destination is "prepared" or "playing") Feed.Publish("loading");
    }
}
