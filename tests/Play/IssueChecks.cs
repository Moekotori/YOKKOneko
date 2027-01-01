using System.Net;
using System.Text.Json;
using YokkoNeko.Core;
using YokkoNeko.Core.Mods;
using YokkoNeko.Runtime;
using YokkoNeko.Runtime.Downloads;

internal static class IssueChecks
{
    public static void Run()
    {
        var locked = new IOException("sharing violation", unchecked((int)0x80070020));
        var full = new IOException("disk full", unchecked((int)0x80070070));
        var denied = new UnauthorizedAccessException("native text");
        Expect(locked, "issue.system.locked");
        Expect(full, "issue.system.full");
        Expect(denied, "issue.system.permission");
        if (DownloadException.Code(locked) != "locked" || DownloadException.Code(full) != "disk_full" ||
            DownloadException.Code(denied) != "denied")
            throw new Exception("Download recovery actions lost the storage cause");
        Expect(new TaskCanceledException("timeout", new TimeoutException()), "issue.system.timeout");
        Expect(new OperationCanceledException(), "issue.system.cancelled");
        Expect(new HttpRequestException("client", null, HttpStatusCode.NotFound), "issue.system.http", "404");
        Expect(new JsonException("bad", "$.items", 9, 5), "issue.system.json", "10", "6");
        Expect(new FileNotFoundException("issue.audio.file", Path.Combine("private", "月 50%.ogg")),
            "issue.file", "月 50%.ogg", "issue.audio.file");
        var reason = Issue.With("issue.quaver.yaml", "32");
        Expect(new AggregateException(new InvalidDataException(reason, new FormatException("native text"))),
            "issue.quaver.yaml", "32");
        const string name = "雨 · ] \"[Expert]\" {0} %s.osr";
        Expect(new ArgumentException(Issue.With("issue.file", name, reason), "path"), "issue.file", name, reason);
        Expect(new Exception("private diagnostic"), "issue.system.unknown", $"0x{new Exception().HResult:X8}");
        Expect(Rejected(() => new ManiaModSet([ManiaModId.Easy, ManiaModId.HardRock])), "issue.mods.difficulty");
        Expect(Rejected(() => new ManiaModSet([ManiaModId.Cover], coverCoverage: 1)), "issue.mods.cover_range");
        Console.WriteLine("Issue codes, parser context, storage and Mod errors OK");
    }

    private static ArgumentException Rejected(Action action)
    {
        try { action(); }
        catch (ArgumentException ex) { return ex; }
        throw new Exception("Expected invalid Mod combination");
    }

    private static void Expect(Exception error, string key, params string[] args)
    {
        string value = FailureReason.Describe(error);
        if (args.Length == 0 ? value != key :
            !(JsonSerializer.Deserialize<string[]>(value) ?? []).SequenceEqual([key, .. args]))
            throw new Exception($"Expected {key}, got {value}");
    }
}
