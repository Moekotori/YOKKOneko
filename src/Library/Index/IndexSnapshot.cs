namespace YokkoNeko.Library.Index;

// Store each chart once. Set and collection links refer to the same chart objects
// after a reload, including duplicate collection members and non-playable siblings.
internal static class IndexSnapshot
{
    private const int MaxCharts = 500_000, MaxCollections = 100_000, MaxMembers = 2_000_000;

    public static void Write(IndexOutput w, string root, ScanResult scan, CancellationToken token)
    {
        if (scan.Charts.Count > MaxCharts || scan.Collections.Count > MaxCollections ||
            scan.Issues.Count > MaxCharts || scan.SkippedFiles.Count > MaxCharts)
            throw new InvalidDataException("issue.library.index_size");
        w.Text(root);
        w.Text(scan.ResolvedPath);
        w.Text(scan.CollectionPath);
        w.Text(scan.LazerDatabase);
        w.Write(scan.Charts.Count);
        var rows = new Dictionary<IndexedChart, int>(scan.Charts.Count, ReferenceEqualityComparer.Instance);
        foreach (var chart in scan.Charts)
        {
            token.ThrowIfCancellationRequested();
            rows.Add(chart, rows.Count);
            IndexChart.Write(w, chart);
            CheckSize();
        }
        w.Write(scan.Sets.Count);
        foreach (var set in scan.Sets)
        {
            token.ThrowIfCancellationRequested();
            w.Text(set.Key);
            w.Write(set.Difficulties.Count);
            foreach (var chart in set.Difficulties) w.Write(rows[chart]);
            CheckSize();
        }
        w.Write(scan.Collections.Count);
        int remaining = MaxMembers;
        foreach (var collection in scan.Collections)
        {
            token.ThrowIfCancellationRequested();
            remaining -= collection.Charts.Count + collection.MissingMd5.Count;
            if (remaining < 0) throw new InvalidDataException("issue.library.index");
            w.Text(collection.Name);
            w.Write(collection.Charts.Count);
            foreach (var chart in collection.Charts) w.Write(rows[chart]);
            w.Write(collection.MissingMd5.Count);
            for (int i = 0; i < collection.MissingMd5.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                w.Text(collection.MissingMd5[i]);
                w.Write(collection.Position(i));
                CheckSize();
            }
        }
        w.Write(scan.Issues.Count);
        foreach (var issue in scan.Issues)
        {
            w.FileRef(issue.File);
            w.Text(issue.Reason);
            CheckSize();
        }
        w.Write(scan.SkippedFiles.Count);
        foreach (var file in scan.SkippedFiles) { w.FileRef(file); CheckSize(); }

        void CheckSize()
        {
            if (w.BytesWritten > SongIndexCache.MaxBytes) throw new InvalidDataException("issue.library.index_size");
        }
    }

    public static ScanResult Read(IndexInput r, string root, CancellationToken token, bool legacy)
    {
        if (r.Required() != root) throw new InvalidDataException("issue.library.index");
        string resolved = r.Required();
        string? collectionPath = r.Text(), database = r.Text();
        if (!Path.IsPathFullyQualified(resolved) || database != null && database != resolved)
            throw new InvalidDataException("issue.library.index");
        var charts = new IndexedChart[r.Count(MaxCharts)];
        for (int i = 0; i < charts.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            charts[i] = IndexChart.Read(r, database, i == 0 ? null : charts[i - 1]);
        }
        var sets = new BeatmapSet[r.Count(charts.Length)];
        var seen = new bool[charts.Length];
        int remaining = charts.Length;
        for (int i = 0; i < sets.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            string key = r.Required();
            var members = new IndexedChart[r.Count(remaining)];
            if (members.Length == 0) throw new InvalidDataException("issue.library.index");
            remaining -= members.Length;
            for (int j = 0; j < members.Length; j++)
            {
                int row = r.Count(charts.Length - 1);
                if (seen[row]) throw new InvalidDataException("issue.library.index");
                seen[row] = true;
                members[j] = charts[row];
            }
            sets[i] = new(key, members);
        }
        if (remaining != 0) throw new InvalidDataException("issue.library.index");
        var collections = new OsuCollection[r.Count(MaxCollections)];
        remaining = MaxMembers;
        for (int i = 0; i < collections.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            string name = r.Required();
            var members = new IndexedChart[r.Count(remaining)];
            remaining -= members.Length;
            for (int j = 0; j < members.Length; j++) members[j] = charts[r.Count(charts.Length - 1)];
            var missing = new string[r.Count(remaining)];
            remaining -= missing.Length;
            int[] positions = legacy || missing.Length == 0 ? [] : new int[missing.Length];
            for (int j = 0; j < missing.Length; j++)
            {
                token.ThrowIfCancellationRequested();
                missing[j] = r.Required();
                if (legacy) continue;
                positions[j] = r.Count(members.Length + j);
                if (j > 0 && positions[j] <= positions[j - 1]) throw new InvalidDataException("issue.library.index");
            }
            collections[i] = new(name, members, missing) { MissingPositions = positions };
        }
        var issues = new ScanIssue[r.Count(MaxCharts)];
        for (int i = 0; i < issues.Length; i++)
            issues[i] = new(r.FileRef() ?? throw new InvalidDataException("issue.library.index"), r.Required());
        var skipped = new LibraryFile[r.Count(MaxCharts)];
        for (int i = 0; i < skipped.Length; i++) skipped[i] = r.FileRef() ?? throw new InvalidDataException("issue.library.index");
        if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("issue.library.index");
        var progress = new ScanProgress(charts.Length, charts.Length, charts.Length, skipped.Length, issues.Length);
        return new(charts, issues, progress, true)
        {
            ResolvedPath = resolved, CollectionPath = collectionPath, LazerDatabase = database,
            Sets = sets, Collections = collections, SkippedFiles = skipped
        };
    }

    // A verified, unchanged snapshot must not reset the carousel or restart the preview.
    public static bool Same(ScanResult cached, ScanResult current, CancellationToken token)
    {
        if (!current.IsComplete || cached.RefreshZipMembers != current.RefreshZipMembers ||
            cached.ResolvedPath != current.ResolvedPath ||
            cached.CollectionPath != current.CollectionPath || cached.LazerDatabase != current.LazerDatabase ||
            cached.Charts.Count != current.Charts.Count || cached.Sets.Count != current.Sets.Count ||
            cached.Collections.Count != current.Collections.Count || !cached.Issues.SequenceEqual(current.Issues) ||
            !cached.SkippedFiles.SequenceEqual(current.SkippedFiles)) return false;
        for (int i = 0; i < cached.Charts.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            if (cached.Charts[i] != current.Charts[i]) return false;
        }
        for (int i = 0; i < cached.Sets.Count; i++)
            if (cached.Sets[i].Key != current.Sets[i].Key) return false;
        for (int i = 0; i < cached.Collections.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var a = cached.Collections[i];
            var b = current.Collections[i];
            if (a.Name != b.Name || !a.Charts.SequenceEqual(b.Charts) || !a.MissingMd5.SequenceEqual(b.MissingMd5) ||
                !a.MissingPositions.AsSpan().SequenceEqual(b.MissingPositions))
                return false;
        }
        return true;
    }
}
