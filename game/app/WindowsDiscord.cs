using Godot;
#if GODOT_WINDOWS
using System;
using System.Collections.Generic;
using YokkoNeko.Bridge;
using YokkoNeko.Core;
using YokkoNeko.Runtime.Play;
using YokkoNeko.Windows.Discord;
#endif

namespace YokkoNeko.App;

public partial class WindowsDiscord : Node
{
#if GODOT_WINDOWS
    private const string ApplicationId = "1586936907969990658";
    private const string Preferences = "user://discord.cfg";
    private static readonly Artwork Logo = new("heartbeat", "YOKKO");
    private readonly long opened = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    private readonly List<(CanvasItem View, string Label)> pages = new();
    private readonly Timer sample = new() { WaitTime = 15, IgnoreTimeScale = true };
    private readonly Timer selection = new() { OneShot = true, WaitTime = 0.65, IgnoreTimeScale = true };
    private DiscordClient? client;
    public DiscordSocial Social { get; } = new();
    public string Contest { get; set; } = "";
    private ChartMetadata? selected, homeChart;
    private string listening = "", musician = "";
    private Timestamps? homeTime;
    private string lobby = "net.title";
    private PlayBridge? round;
    private string title = "", artist = "", layout = "", difficulty = "";
    private bool saveFailed;
    public bool DefaultEnabled => true;
    public bool Enabled => client != null;
    public string Status => saveFailed ? "studio.save_error" : client?.Status switch
    {
        Connection.Connected => "discord.connected",
        Connection.Waiting => "discord.waiting",
        Connection.Rejected => "discord.rejected",
        _ => "discord.hint"
    };

    public override void _Ready()
    {
        AddChild(sample);
        Social.Changed += Refresh;
        sample.Timeout += Refresh;
        AddChild(selection);
        selection.Timeout += Refresh;
        using var config = new ConfigFile();
        if (FileAccess.FileExists(Preferences) && config.Load(Preferences) != Error.Ok) return;
        if (config.GetValue("sharing", "enabled", DefaultEnabled).AsBool()) Start();
    }

    public void SetEnabled(bool enabled)
    {
        if (enabled == Enabled) return;
        if (enabled) Start();
        else
        {
            sample.Stop();
            selection.Stop();
            _ = client!.Stop();
            client = null;
            Social.Bind(null);
        }
        using var config = new ConfigFile();
        config.SetValue("sharing", "enabled", enabled);
        saveFailed = config.Save(Preferences) != Error.Ok;
    }

    private void Start()
    {
        client = new DiscordClient(ApplicationId);
        Social.Bind(client);
        Refresh();
    }

    public void WatchPage(CanvasItem view, string label)
    {
        pages.Add((view, label));
        view.VisibilityChanged += Refresh;
        view.TreeExiting += () =>
        {
            view.VisibilityChanged -= Refresh;
            pages.Remove((view, label));
            Refresh();
        };
        Refresh();
    }

    public void BindRound(PlayBridge source)
    {
        round = source;
        source.StateChanged += OnState;
        source.TreeExiting += () =>
        {
            source.StateChanged -= OnState;
            round = null;
            sample.Stop();
        };
    }

    public void SelectChart(SongCatalog catalog, int index, string name, string performer, string keys, string version)
    {
        (title, artist, layout, difficulty) = (name, performer, keys, version);
        selected = (uint)index < catalog.Charts.Length ? catalog.Selected(index).Metadata : null;
        if (client != null) selection.Start();
    }

    public void HomeTrack(HomeMusic music, string name, bool library, double position, double duration)
    {
        var metadata = library ? music.Current?.Metadata : null;
        listening = name;
        musician = metadata == null ? "" : SongCatalog.Artist(metadata);
        homeChart = metadata;
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        homeTime = duration > position && position >= 0 && double.IsFinite(duration)
            ? new(now - (long)position, now + (long)Math.Ceiling(duration - position)) : null;
        if (client != null && round?.Live == null) Refresh();
    }

    public void LobbyPage(string label)
    {
        if (label == lobby) return;
        lobby = label;
        Refresh();
    }

    private void OnState(string state, string message)
    {
        sample.Stop();
        selection.Stop();
        if (state is "playing" or "paused" or "replay_paused" or "results" or "select" or "error")
            Refresh();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && IsNodeReady()) Refresh();
    }

    private void Refresh()
    {
        if (client == null) return;
        selection.Stop();
        if (round?.Presence() is { } play)
        {
            if (!play.Results && !play.Paused && sample.IsStopped()) sample.Start();
            var mode = play.Mode switch
            {
                PlayMode.Dan => "dan.short",
                PlayMode.Practice => "discord.practice",
                PlayMode.Replay => "play.replay",
                PlayMode.Auto => "mods.AD",
                PlayMode.Cinema => "mods.CN",
                _ => Contest == "" ? "discord.playing" : Contest
            };
            string label = mode == "discord.playing" && (play.Paused || play.Results) ? "" : Tr(mode);
            string phase = play.Paused ? Tr("play.paused") : "";
            if (play.Results)
            {
                if (play.Failed) phase = Tr("trial.failed");
                else label = Tr("discord.results").Replace("{0}", label).Trim();
            }
            var activity = DiscordActivity.Round(play, label, phase, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), Logo)
                .Link(DiscordChart.From(round.PlayingMetadata));
            client.Publish(YokkoNeko.Runtime.Online.LiveCapture.Supported(round.Live) ? Social.Apply(activity) : activity);
            return;
        }
        var page = pages.FindLast(p => p.View.IsVisibleInTree()).Label ?? "discord.home";
        var menu = page switch
        {
            "discord.select" => DiscordActivity.Menu(Tr(page), opened, Logo, title, artist, layout, difficulty)
                .Link(DiscordChart.From(selected)),
            "discord.home" when listening != "" => DiscordActivity.Menu(Tr("discord.listening"), opened, Logo,
                listening, musician).Link(DiscordChart.From(homeChart)) with { timestamps = homeTime },
            "net.title" => DiscordActivity.Menu(Tr(lobby), opened, Logo),
            _ => DiscordActivity.Menu(Tr(page), opened, Logo)
        };
        client.Publish(Social.Apply(menu));
    }

    public override void _ExitTree()
    {
        Social.Changed -= Refresh;
        Social.Bind(null);
        if (client != null) client.Stop().Wait(250);
        client = null;
    }
#endif
}
