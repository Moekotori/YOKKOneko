using static YokkoNeko.Updates.ReleaseManifest;

namespace YokkoNeko.Updates;

public sealed class WindowsUpdate : IDisposable
{
    private readonly HttpClient http = new(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(5) });
    private readonly InstallPaths paths;
    private readonly ReleaseSource source;
    private AvailableUpdate? update;
    private bool staged;
    public string Installed { get; private set; } = "";
    public ReleaseManifest? Target => update?.Target;
    public long DownloadBytes => update?.DownloadBytes ?? 0;

    public WindowsUpdate(string directory)
    {
        paths = new(directory);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("YokkoNeko-Updater/1.0");
        source = new(http);
    }

    public bool Initialize(bool headless)
    {
        if (!File.Exists(paths.Live(Name))) return false;
        if (headless)
        {
            if (Environment.GetEnvironmentVariable("YOKKO_UPDATE_PROBE") == "1")
                File.WriteAllText(paths.Work("probe"), "ready");
            return false;
        }
        if (File.Exists(paths.Work("pending")))
        {
            InstallerLaunch.Start(paths, true);
            return true;
        }
        Installed = SignedRelease.Verify(File.ReadAllBytes(paths.Live(Name))).Version;
        return false;
    }

    public async Task Check(CancellationToken token)
    {
        staged = false;
        update = await source.Check(paths, token);
    }

    public async Task Download(Action<long, long> progress, CancellationToken token)
    {
        if (update is null) throw new InvalidOperationException("issue.update.none");
        await new UpdateStaging(paths, source).Prepare(update, progress, token);
        staged = true;
    }

    public void Install()
    {
        if (!staged) throw new InvalidOperationException("issue.update.pending");
        InstallerLaunch.Start(paths, false);
    }

    public void Dispose() => http.Dispose();
}
