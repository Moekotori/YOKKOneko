using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using YokkoNeko.Runtime.Online;

namespace YokkoNeko.Server;

internal sealed class Rejected(string code, int status = 400) : Exception(code)
{
    public int Status { get; } = status;
}

internal sealed class Accounts(ScoreDatabase database, TimeProvider clock)
{
    private static readonly PasswordHasher<string> Passwords = new();
    private static readonly string Missing = Passwords.HashPassword("", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
    private readonly Dictionary<string, Ticket> active = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> byName = new(StringComparer.OrdinalIgnoreCase);

    public Ticket Enter(Credentials credentials, bool register)
    {
        string name = credentials.Name?.Trim().Normalize() ?? "";
        if (name.Length is < 3 or > 20 || name.Any(ch => !char.IsLetterOrDigit(ch) && ch != '_') ||
            credentials.Password is not { Length: >= 12 and <= 128 })
            throw new Rejected("credentials");
        string id = name.ToUpperInvariant();
        if (register)
        {
            if (!database.Create(id, name, Passwords.HashPassword(id, credentials.Password)))
                throw new Rejected("name_taken", 409);
        }
        else
        {
            var existing = database.Find(id);
            var valid = Passwords.VerifyHashedPassword(id, existing?.Hash ?? Missing, credentials.Password);
            if (valid == PasswordVerificationResult.Failed || existing == null) throw new Rejected("invalid", 401);
            name = existing.Value.Name;
        }
        var ticket = new Ticket(name, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
            clock.GetUtcNow().AddHours(12).ToUnixTimeMilliseconds());
        lock (active)
        {
            if (byName.TryGetValue(name, out string? previous)) active.Remove(previous);
            if (active.Count >= 4096)
            {
                long now = clock.GetUtcNow().ToUnixTimeMilliseconds();
                foreach (var session in active.Values.Where(t => t.Expires <= now).ToArray()) Remove(session);
                if (active.Count >= 4096) throw new Rejected("busy", 503);
            }
            active[ticket.Token] = ticket;
            byName[name] = ticket.Token;
        }
        return ticket;
    }

    public string Require(HttpContext context, bool logout = false)
    {
        string value = context.Request.Headers.Authorization.ToString();
        lock (active)
        {
            if (!value.StartsWith("Bearer ", StringComparison.Ordinal) ||
                !active.TryGetValue(value[7..], out var ticket)) throw new Rejected("expired", 401);
            bool expired = ticket.Expires <= clock.GetUtcNow().ToUnixTimeMilliseconds();
            if (logout || expired) Remove(ticket);
            if (expired) throw new Rejected("expired", 401);
            return ticket.Name;
        }
    }

    private void Remove(Ticket ticket)
    {
        active.Remove(ticket.Token);
        byName.Remove(ticket.Name);
    }
}
