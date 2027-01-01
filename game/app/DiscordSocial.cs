using Godot;
#if GODOT_WINDOWS
using System;
using Environment = System.Environment;
using YokkoNeko.Bridge;
using YokkoNeko.Windows.Discord;
#endif

namespace YokkoNeko.App;

// Only the current host may offer a route, and only for the session they explicitly chose.
public partial class DiscordSocial : RefCounted
{
    [Signal] public delegate void EnabledChangedEventHandler(bool enabled);
#if GODOT_WINDOWS
    internal DiscordClient? Client { get; private set; }
    internal event Action? Changed;
    private DiscordInvite? offer;
    private DiscordParty? party;
    private DiscordNotice? request;
    public bool Enabled => Client != null;
    public bool HasNotice => Client?.HasNotice == true;
    public bool RoomShared => offer is { Spectate: false };
    public bool LiveShared => offer is { Spectate: true };

    internal void Bind(DiscordClient? client)
    {
        Client = client;
        request = null;
        offer = null;
        party = null;
        EmitSignal(SignalName.EnabledChanged, Enabled);
    }

    internal DiscordActivity Apply(DiscordActivity activity) =>
        offer != null && party != null ? activity.Share(party, offer) : activity;

    public void ShareRoom(OnlineBridge account)
    {
        if (!Enabled || account.Client?.Room is not { StartUtc: 0 } room ||
            room.Host != account.Account() || room.Players.Length is < 1 or >= 8)
        {
            EndRoom();
            return;
        }
        Change(new(account.ServiceTag(), room.Code, room.Chart), room.Players.Length);
    }

    public void ShareLive(OnlineBridge account, SpectatorBridge live)
    {
        if (Enabled && account.Account() != "" && live.Sharing() != "")
            Change(new(account.ServiceTag(), live.Sharing(), ""), 0);
    }

    private void Change(DiscordInvite? next, int count)
    {
        if (next != null && DiscordInvite.Parse(next.Secret, next.Spectate) == null) next = null;
        if (next == offer && party?.Count == count) return;
        if (offer != next) request = null;
        party = next == null ? null : new(offer?.Code == next.Code && party != null ? party.id :
            Guid.NewGuid().ToString("N"), count);
        offer = next;
        Changed?.Invoke();
    }

    public void EndRoom() { if (RoomShared) Change(null, 0); }
    public void EndLive() { if (LiveShared) Change(null, 0); }

    public Godot.Collections.Dictionary TakeNotice()
    {
        if (Client?.TakeNotice() is not { } item || item.Expires <= Environment.TickCount64) return new();
        if (item.Invite is { } invite)
            return new() { ["code"] = invite.Code, ["service"] = invite.Scope, ["chart"] = invite.Chart,
                ["spectate"] = invite.Spectate, ["remaining"] = item.Expires - Environment.TickCount64 };
        if (offer?.Secret != item.Offered) return new();
        request = item;
        return new() { ["request"] = item.Name, ["remaining"] = item.Expires - Environment.TickCount64 };
    }

    public void Answer(bool allow)
    {
        if (request is { } item && item.Expires > Environment.TickCount64 && item.Offered == offer?.Secret)
            Client?.Respond(new(item.User, allow, item.Offered));
        request = null;
    }
#endif
}
