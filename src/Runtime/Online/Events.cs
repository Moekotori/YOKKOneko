using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Online;

public sealed record EventRequest(string Action, string Id = "", string Title = "", string[]? Charts = null,
    int Hours = 24, int Players = 16, int Attempts = 3, string Chart = "", string Entry = "", Submission? Play = null);

public sealed record EventInfo(string Id, string Title, string Host, long Ends, int Players, int Attempts, int Count);
public sealed record EventSong(string Chart, string Title, int Used, int Best);
public sealed record EventRank(string Name, long Points, int Finished);
public sealed record EventPage(EventInfo[] List, EventSong[] Songs, EventRank[] Scores, int Streak = 0, string Entry = "")
{
    public static MatchRules Rules(string chart) => new(chart, ManiaModConfigurationCodec.Capture(ManiaModSet.Empty),
        JudgementProfile.Preset(JudgeStyle.OsuLazer));
}
