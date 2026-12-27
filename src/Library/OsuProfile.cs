using System.Globalization;
using Realms;
using YokkoNeko.Core.Play;

namespace YokkoNeko.Library;

// Only the allowlisted preferences cross the library boundary. The skin is a
// reference to the active package, never a request to import an entire installation.
public sealed record OsuProfile(Dictionary<string, string[]> Bindings, Dictionary<string, int> Settings,
    double? Speed, OsuActiveSkin? Skin, string SkinProblem)
{
    public Dictionary<string, string> Catalog { get; } = new();
    public string CatalogProblem { get; private set; } = "";

    public static OsuProfile Read(string path, CancellationToken token, bool includeSkin = true, bool includeCatalog = false)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        bool lazer = LibraryPaths.IsLazerDatabase(path);
        if (!File.Exists(path)) throw new FileNotFoundException("issue.system.file", path);
        if (!lazer && !path.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("issue.keys.source");
        var settings = new Dictionary<string, int>();
        string? skin = null;
        double? speed = null;
        ReadPreferences(lazer ? Path.Combine(folder, "game.ini") : path);
        if (lazer) ReadPreferences(Path.Combine(folder, "framework.ini"));
        using var db = lazer ? Realm.GetInstance(new RealmConfiguration(path)
            { IsDynamic = true, IsReadOnly = true }) : null;
        var keys = db != null ? OsuShortcuts.Read(db) : OsuShortcuts.Read(path);
        if (db != null && db.Schema.Any(s => s.Name == "RulesetSetting"))
            foreach (var row in db.DynamicApi.All("RulesetSetting"))
            {
                var data = row.DynamicApi;
                if (data.Get<string>("RulesetName") == "mania" && data.Get<string>("Key") == "ScrollSpeed"
                    && data.Get<int>("Variant") == 0) speed = SpeedValue(data.Get<string>("Value"));
            }
        token.ThrowIfCancellationRequested();
        OsuProfile result;
        try
        {
            var selected = includeSkin ? OsuActiveSkin.Resolve(path, db, skin, token) : null;
            result = new(keys, settings, speed, selected, "");
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            result = new(keys, settings, speed, null, Runtime.FailureReason.Describe(e));
        }
        if (includeCatalog)
        {
            try { OsuSkinCatalog.Read(path, db, result.Catalog, result.Skin, token); }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                result.CatalogProblem = Runtime.FailureReason.Describe(e);
            }
        }
        return result;

        void ReadPreferences(string file)
        {
            if (!File.Exists(file)) return;
            if (new FileInfo(file).Length > 4 * 1024 * 1024) throw new InvalidDataException("issue.keys.size");
            foreach (var line in File.ReadLines(file))
            {
                token.ThrowIfCancellationRequested();
                int equals = line.IndexOf('=');
                if (equals < 1) continue;
                var value = line[(equals + 1)..].Trim();
                switch (line[..equals].Trim().ToLowerInvariant())
                {
                    case "skin": skin = value; break;
                    case "maniaspeed" or "maniascrollspeed" when !lazer: speed = SpeedValue(value); break;
                    case "dimlevel": Percent("dim", value, lazer); break;
                    case "volumemusic": Percent("music", value, lazer); break;
                    case "volumeeffect":
                    case "volumeeffects": Percent("hits", value, lazer); break;
                    case "showstoryboard":
                    case "storyboard": Flag("storyboard", value); break;
                    case "prefernovideo": Flag("video", value, true); break;
                    case "video": Flag("video", value); break;
                    case "universaloffset" when !lazer:
                    case "audiooffset" when lazer:
                        // lazer adds to the source clock. YOKKO subtracts from it.
                        if (Number(value) is >= -500 and <= 500 and double ms)
                            settings["global"] = (int)Math.Round(lazer ? -ms : ms);
                        break;
                }
            }
        }

        void Percent(string key, string text, bool fraction)
        {
            if (Number(text) is not double value) return;
            if (fraction) value *= 100;
            if (value is >= 0 and <= 100) settings[key] = (int)Math.Round(value);
        }

        void Flag(string key, string text, bool invert = false)
        {
            if (!bool.TryParse(text, out bool flag) && text is not ("1" or "0")) return;
            settings[key] = (flag || text == "1") != invert ? 1 : 0;
        }
    }

    private static double? SpeedValue(string text) => Number(text) is >= ManiaScroll.Minimum
        and <= ManiaScroll.Maximum and double value ? value : null;

    private static double? Number(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) ? n : null;
}
