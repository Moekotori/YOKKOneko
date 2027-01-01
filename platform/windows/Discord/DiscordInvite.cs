using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace YokkoNeko.Windows.Discord;

// Versioned, bounded invitation data. Never accept a URL, command or path from Discord.
internal sealed record DiscordInvite(string Scope, string Code, string Chart)
{
    internal bool Spectate => Chart.Length == 0;
    internal string Secret => $"Y1:{Scope}:{Code}:{Chart}";

    private static bool Hex(string s, int length) => s.Length == length && s.All(char.IsAsciiHexDigit);

    internal static DiscordInvite? Parse(string? value, bool spectate)
    {
        if (value is not { Length: <= 128 }) return null;
        var p = value.Split(':');
        if (p.Length != 4 || p[0] != "Y1" || !Hex(p[1], 16)) return null;
        if (spectate) return Hex(p[2], 12) && p[3] == "" ? new(p[1], p[2], "") : null;
        int dash = p[3].IndexOf('-');
        if (!Hex(p[2], 8) || dash is not (32 or 64) || !Hex(p[3][..dash], dash) ||
            !int.TryParse(p[3].AsSpan(dash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out _)) return null;
        return new(p[1], p[2], p[3]);
    }
}

internal sealed record DiscordParty(string id, [property: JsonIgnore] int Count)
{
    public int[]? size => Count > 0 ? [Count, 8] : null;
    public int privacy => 0;
}

internal sealed record DiscordSecrets(string? join, string? spectate);
internal sealed record JoinReply(string User, bool Accept, string Secret);

internal sealed record DiscordNotice(DiscordInvite? Invite, string User, string Name, string Offered)
{
    internal long Expires { get; } = Environment.TickCount64 + 120000;

    internal static DiscordNotice? Parse(JsonElement root, string? evt, string offered)
    {
        if (!root.TryGetProperty("cmd", out var cmd) || !cmd.ValueEquals("DISPATCH") ||
            !root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object) return null;
        static string Field(JsonElement item, string key) =>
            item.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
        if (evt == "ACTIVITY_JOIN_REQUEST" && offered != "" &&
            data.TryGetProperty("user", out var user) && user.ValueKind == JsonValueKind.Object)
        {
            var id = Field(user, "id");
            var name = Field(user, "username");
            if (id.Length is >= 1 and <= 20 && id.All(char.IsAsciiDigit) &&
                name.Length is >= 1 and <= 64 && !name.Any(char.IsControl)) return new(null, id, name, offered);
        }
        if (evt is not ("ACTIVITY_JOIN" or "ACTIVITY_SPECTATE")) return null;
        var invite = DiscordInvite.Parse(Field(data, "secret"), evt == "ACTIVITY_SPECTATE");
        return invite == null ? null : new(invite, "", "", "");
    }
}
