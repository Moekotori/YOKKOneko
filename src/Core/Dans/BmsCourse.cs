namespace YokkoNeko.Core.Dans;

// A table identifies a particular chart, not a title, a folder or a level.
// Hash can be an LR2 MD5 or a BMSON SHA-256. Only curated entries carry work IDs, event numbers or copy-only links.
public sealed record BmsCourseSong(string Title, string Hash, string Work = "", string Sha256 = "", int Level = 0,
    string Artist = "", bool Difference = false, int Festival = 0, int Entry = 0,
    string SabunUrl = "", string WorkUrl = "", bool Manual = false)
{
    public bool ManualOnly => Difference || Manual;
}
public sealed record BmsCourse(string Series, string Rank, BmsCourseSong[] Songs, int Keys = 7, bool Mirror = true);
