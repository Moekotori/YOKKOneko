using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Runtime.Online;

public sealed record Credentials(string Name, string Password);
public sealed record Ticket(string Name, string Token, long Expires);
public sealed record Problem(string Code);
public sealed record MatchRules(string Chart, ManiaModConfigurationEnvelope Mods, JudgementProfile Judge,
    bool AutoScratch = false)
{
    public static string? Restriction(ManiaModSet mods, bool nsv) =>
        mods.IsAutomation ? "automation" : mods.Drill.HasValue || nsv ? "rules" : null;
}
public sealed record Submission(MatchRules Rules, PlayInput[] Inputs, string Room = "", int Round = 0);
public sealed record Standing(string Name, int Score, double Accuracy, int Combo);
public sealed record Board(string Title, string Rules, Standing[] Rows, Standing? Result = null);
public sealed record RoomCommand(string Action, string Code, MatchRules? Rules = null);
public sealed record Participant(string Name, bool Ready, Standing? Result);
public sealed record RoomResponse(Lobby? Lobby);
public sealed record RoomSong(string Chart, string Title, string Rules, string AddedBy);
public sealed record Lobby(string Code, string Host, string Title, string Chart, string Rules, Participant[] Players,
    int Round, long StartUtc, long ServerUtc)
{
    public RoomSong[] Queue { get; init; } = [];
    public RoomSong[] History { get; init; } = [];
}
