namespace YokkoNeko.Library.Selection;

// ScanBuilder reports on workers, in batches. The selection page samples one
// integer at menu cadence, without enqueueing a main-thread event per file.
public sealed class LibraryProgress : IProgress<ScanProgress>
{
    private int completed, examined;
    public int Examined => Volatile.Read(ref examined);
    void IProgress<ScanProgress>.Report(ScanProgress value) => Volatile.Write(ref examined, completed + value.Examined);
    internal void FinishSource() => completed = Examined;

    internal IProgress<ScanProgress> ForSource() => new Counter(this);

    private sealed class Counter(LibraryProgress total) : IProgress<ScanProgress>
    {
        private int last;
        public void Report(ScanProgress value)
        {
            Interlocked.Add(ref total.examined, value.Examined - last);
            last = value.Examined;
        }
    }
}
