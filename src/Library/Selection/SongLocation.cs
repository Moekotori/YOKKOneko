namespace YokkoNeko.Library.Selection;

// Different mounts create independent objects for the same difficulty. Only the
// outer filesystem path has platform-dependent case rules, never the ZIP entries.
internal readonly record struct SongLocation(LibraryFile File, int Difficulty)
{
    private static readonly StringComparer Paths = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public SongLocation(IndexedChart chart) : this(chart.File, chart.Metadata.DifficultyIndex) { }

    public bool Equals(SongLocation other) => Difficulty == other.Difficulty &&
        Paths.Equals(File.Path, other.File.Path) && File.Container == other.File.Container && File.Entry == other.File.Entry;

    public override int GetHashCode() =>
        HashCode.Combine(Paths.GetHashCode(File.Path), File.Container, File.Entry, Difficulty);
}
