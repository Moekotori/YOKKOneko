using System;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Windows.Discord;

internal sealed record Timestamps(long start, long? end = null);
internal sealed record Artwork(string large_image, string large_text, string? small_image = null, string? small_text = null);
internal sealed record DiscordButton(string label, string url);
internal sealed record DiscordActivity(string details, string? state, Timestamps? timestamps, Artwork? assets)
{
    public int type => 0;
    private static readonly DiscordButton Project = new("YOKKO · GitHub", "https://github.com/Moekotori/YOKKOneko");
    public DiscordParty? party { get; init; }
    public DiscordSecrets? secrets { get; init; }
    [JsonIgnore] public DiscordButton? Chart { get; init; }
    public string? details_url => Chart?.url;
    public DiscordButton[]? buttons => secrets != null ? null : Chart == null ? [Project] : [Chart, Project];

    internal DiscordActivity Link(DiscordChart? link) => link == null ? this : this with
    {
        Chart = new(link.Site, link.Page),
        assets = new(link.Cover, details, "heartbeat", "YOKKO")
    };

    internal DiscordActivity Share(DiscordParty party, DiscordInvite invite) => this with
    {
        party = party,
        secrets = invite.Spectate ? new(null, invite.Secret) : new(invite.Secret, null)
    };

    internal static DiscordActivity Menu(string label, long opened, Artwork? art,
        string title = "", string artist = "", string layout = "", string difficulty = "")
    {
        string song = Join(" — ", Clean(title), Clean(artist));
        return song.Length == 0 ? new(label, null, new(opened), art) :
            new(Line(song), Line(Join(" · ", label, layout, Clean(difficulty))), new(opened), art);
    }

    internal static DiscordActivity Round(RoundPresence round, string mode, string phase, long nowMs, Artwork? art)
    {
        string song = Join(" — ", Clean(round.Title), Clean(round.Artist));
        string rate = round.Rate > 0 && Math.Abs(round.Rate - 1) >= 0.001
            ? FormattableString.Invariant($"{round.Rate:0.##}×") : "";
        string stats = round.Accuracy is double accuracy && round.Mode is not (PlayMode.Auto or PlayMode.Cinema)
            ? FormattableString.Invariant($"{accuracy * 100:0.00}% · {round.Combo}x") : "";
        string state = Join(" · ", phase, mode, round.Layout, rate,
            round.Mods.Length > 0 ? "+" + round.Mods : "", stats, Clean(round.Difficulty));
        Timestamps? times = null;
        if (!round.Paused && !round.Results && !round.DynamicRate && round.Rate > 0 &&
            double.IsFinite(round.PositionMs) && round.PositionMs < round.EndMs)
        {
            // Position includes lead-in, skip and replay seek. RPC timestamps are Unix seconds.
            long start = (long)Math.Floor((nowMs - Math.Max(0, round.PositionMs - round.StartMs) / round.Rate) / 1000);
            long end = (long)Math.Ceiling((nowMs + (round.EndMs - round.PositionMs) / round.Rate) / 1000);
            times = new(start, end);
        }
        return new(Line(song.Length == 0 ? "YOKKO" : song), Line(state), times, art);
    }

    private static string Join(string separator, params string[] fields) =>
        string.Join(separator, fields.Where(s => !string.IsNullOrWhiteSpace(s)));

    private static string Clean(string text)
    {
        text = text.Trim();
        if (text.StartsWith('/') || text.Contains(":/") || text.Contains('\\')) return "";
        return text;
    }

    // Bound by UTF-8 bytes, without splitting non-BMP characters or leaking control codes.
    private static string Line(string text)
    {
        var line = new StringBuilder();
        int bytes = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsControl(rune) || Rune.IsWhiteSpace(rune))
            {
                if (line.Length == 0 || line[^1] == ' ') continue;
                line.Append(' ');
                bytes++;
                continue;
            }
            if ((bytes += rune.Utf8SequenceLength) > 124) { line.Append('…'); break; }
            if (rune.IsBmp) line.Append((char)rune.Value);
            else line.Append(rune.ToString());
        }
        string value = line.ToString().TrimEnd();
        return value.Length < 2 ? value + " · YOKKO" : value;
    }
}
