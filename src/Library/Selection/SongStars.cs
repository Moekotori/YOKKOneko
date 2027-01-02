using YokkoNeko.Core.Mods;
using YokkoNeko.Core.Play;
using YokkoNeko.Runtime.Play;

namespace YokkoNeko.Library.Selection;

public sealed record SongRating(ChartDifficulty Difficulty, int EndMs, bool HasMines = false, bool HasSv = false)
{
    // Keep the seven radar axes with the overall MSD, never the full note stream.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public float[]? Msd { get; init; }
}

// One projection per immutable song index, algorithm, layout and Mod set.
// A superseded job can never publish a result into the next projection.
public sealed class SongStars(SongIndex index, StarCache cache, StarAlgorithm algorithm,
    ManiaModSet mods, bool autoScratch, MsdCalculator? calculator = null)
{
    public MsdCalculator? Calculator => calculator;
    private sealed record LastPattern(int Id, ChartPattern Value);
    private LastPattern? recentPattern;
    internal PlayableCache Playables { get; private init; } = new(index, mods, autoScratch);
    private SkillProjection? skills;
    internal SkillProjection Skills => LazyInitializer.EnsureInitialized(ref skills,
        () => new SkillProjection(this, Playables, mods));
    internal ManiaModSet Mods => mods;
    internal bool AutoScratch => autoScratch;
    private PatternTags? tags;
    internal PatternTags Tags => LazyInitializer.EnsureInitialized(ref tags,
        () => new PatternTags(index.Charts.Length, Playables, mods));
    // Explicit msd searches and the picker use the same Etterna results.
    private StarProjections? projections;
    internal SongStars Etterna => ForAlgorithm(StarAlgorithm.Etterna);
    private readonly SongRating?[] rows = new SongRating?[index.Charts.Length];
    private readonly Lazy<byte[]> cacheMisses = new(() => new byte[index.Charts.Length]);
    private readonly Lazy<SemaphoreSlim?[]> loading = new(() => new SemaphoreSlim?[index.Charts.Length]);
    internal StarCache Cache => cache;
    private double[]? importedValues;
    internal StarOrder Order { get; } = new(index);
    private StarRangeView ranges = new();
    internal StarRangeView Ranges => Volatile.Read(ref ranges);
    internal PatternView PatternView { get; private init; } = new();
    // The label belongs to the source difficulty. CS, rate and star changes
    // replace ratings but should not blank badges or rescan the whole SV filter.
    private Lazy<sbyte[]> AutomaticSv { get; init; } = new(() => new sbyte[index.Charts.Length]);
    private static readonly SongRating unavailable = new(default, -1);
    public StarAlgorithm Algorithm => algorithm;
    public bool Matches(StarAlgorithm requested, ManiaModSet active, bool scratch) =>
        requested == algorithm && mods.Equals(active) && autoScratch == scratch;

    public SongRating? Get(int id) => Volatile.Read(ref rows[id]) is { EndMs: >= 0 } result ? result : null;
    internal MsdCalculator? CalculatorFor(int id)
    {
        var saved = Get(id)?.Msd ?? Volatile.Read(ref projections)?.Etterna?.Get(id)?.Msd;
        return saved == null ? calculator : (_, _) => saved;
    }

    // A broad osu! no-Mod filter reads this column without completing detail
    // rows. A later detail result, including a failed read, takes precedence.
    internal void PrepareImported(CancellationToken token)
    {
        if (algorithm != StarAlgorithm.Osu || !mods.IsEmpty || Volatile.Read(ref importedValues) != null) return;
        var values = new double[rows.Length];
        for (int id = 0; id < values.Length; id++)
        {
            if ((id & 255) == 0) token.ThrowIfCancellationRequested();
            values[id] = SourceValue(id) ?? 0;
        }
        Interlocked.CompareExchange(ref importedValues, values, null);
    }

    private double? ImportedStars(int id)
    {
        if (algorithm != StarAlgorithm.Osu || !mods.IsEmpty) return null;
        if (Volatile.Read(ref importedValues) is { } values)
            return values[id] > 0 ? values[id] : null;
        return SourceValue(id);
    }

    private double? SourceValue(int id)
    {
        var osu = index.Charts[id].Metadata.Osu;
        var value = osu?.StarRating ?? osu?.Stable?.NoModStars;
        return value is > 0 and < double.PositiveInfinity ? value : null;
    }

    public double? Value(int id)
    {
        var row = Volatile.Read(ref rows[id]);
        if (row == null) return ImportedStars(id);
        var d = row.Difficulty;
        return row.EndMs >= 0 && (d.Algorithm != StarAlgorithm.Etterna || d.Stars > 0) ? d.Stars : null;
    }

    internal bool NeedsRating(int id) => Pending(id) && !ImportedStars(id).HasValue;
    public bool Pending(int id) => Volatile.Read(ref rows[id]) == null;
    public SongStars WithOptions(StarAlgorithm next, ManiaModSet active, bool scratch) =>
        WithOptions(next, active, scratch, calculator);

    public SongStars WithOptions(StarAlgorithm next, ManiaModSet active, bool scratch, MsdCalculator? calc)
    {
        next = ChartDifficulty.Select(next);
        if (scratch != autoScratch) return new(index, cache, next, active, scratch, calc);
        if (!mods.Equals(active) || calc != calculator)
            return new(index, cache, next, active, scratch, calc) { AutomaticSv = AutomaticSv };
        return ForAlgorithm(next);
    }

    private SongStars ForAlgorithm(StarAlgorithm next)
    {
        if (next == algorithm) return this;
        var views = LazyInitializer.EnsureInitialized(ref projections, () => new StarProjections(this));
        return views.GetOrAdd(next, () => new SongStars(index, cache, next, mods, autoScratch, calculator)
        {
            projections = views, AutomaticSv = AutomaticSv, Playables = Playables,
            tags = Tags, PatternView = PatternView
        });
    }

    public bool? HasSv(int id, SongHistory history)
    {
        if (history.SvOverride(index.Charts[id]) is bool manual) return manual;
        if (!AutomaticSv.IsValueCreated) return null;
        return Volatile.Read(ref AutomaticSv.Value[id]) switch { 1 => true, -1 => false, _ => null };
    }

    private void Publish(int id, SongRating rating)
    {
        Volatile.Write(ref AutomaticSv.Value[id], (sbyte)(rating.HasSv ? 1 : -1));
        Volatile.Write(ref rows[id], rating);
        if (ImportedStars(id) is double source && source != rating.Difficulty.Stars) InvalidateViews();
    }

    private void InvalidateViews()
    {
        Order.Invalidate();
        // In-flight queries can finish only into the old view.
        Volatile.Write(ref ranges, new StarRangeView());
    }

    // Reuse the parsed difficulty and scratch layout. A pending rating is not evidence of a mine.
    private bool SupportsMines(int id) => index.Charts[id].Metadata.Format is
        Core.ChartFormat.Bms or Core.ChartFormat.Etterna or Core.ChartFormat.Quaver;
    public bool? HasMines(int id) => Pending(id) && SupportsMines(id) ? null : Get(id)?.HasMines ?? false;

    // Never block navigation for an unrated chart. Prefer the previous key count and
    // on equal distances prefer the lower star rating.
    public int Recommend(SongGroup group, int keys, double target)
    {
        int best = 0;
        var cost = (2, double.PositiveInfinity, true);
        for (int i = 0; i < group.Charts.Length; i++)
        {
            int id = group.Charts[i];
            var m = index.Charts[id].Metadata;
            double stars = Value(id) ?? (algorithm == StarAlgorithm.Etterna ? double.PositiveInfinity : SongIndex.Level(m));
            var candidate = (keys == m.Keys ? 0 : 1, Math.Abs(stars - target), stars > target);
            if (candidate.CompareTo(cost) < 0) { cost = candidate; best = i; }
        }
        return best;
    }

    public (PatternSkill Primary, PatternSkill Secondary) Labels(int id) =>
        Volatile.Read(ref tags)?.Labels(id) ?? default;

    // Selected difficulty first, then the other visible badges and card strips.
    // Yield between batches so the selection can change without waiting for all rows.
    public async Task ResolveVisibleAsync(int[] ids, Action refreshed, CancellationToken token, bool replacing = false,
        int patternCount = 0)
    {
        // Only rows showing a difficulty name need labels. The remaining IDs
        // feed the small star strips on collapsed groups.
        bool NeedsLabels(int slot) => slot < patternCount && Tags.Pending(ids[slot]) &&
            !ReferenceEquals(Volatile.Read(ref rows[ids[slot]]), unavailable);
        bool NeedsWork(int slot) => Pending(ids[slot]) || NeedsLabels(slot);
        void ResolveSlot(int slot)
        {
            int id = ids[slot];
            ResolveRating(id, token, null, null, analyze: NeedsLabels(slot));
            // A disk hit can have a rating without any pattern information.
            if (NeedsLabels(slot)) Tags.Resolve(id, CalculatorFor(id), token);
        }
        var slots = Enumerable.Range(0, ids.Length);
        if (!slots.Any(NeedsWork))
        {
            // The superseded worker may have published the last row just
            // before its main-thread notification was cancelled.
            if (replacing && ids.Length > 0 && !token.IsCancellationRequested) refreshed();
            return;
        }
        await Task.Delay(85, token);
        token.ThrowIfCancellationRequested();
        // Neighbouring cards mostly overlap. A batch containing only cached
        // ratings would still cause every visible badge to be rebound.
        var missing = slots.Where(NeedsWork).ToArray();
        if (missing.Length == 0)
        {
            refreshed(); // Another worker finished while we waited.
            return;
        }
        // During a run of selections keep disk hits fast, but avoid parsing
        // and rating charts that are only heard for a fraction of a second.
        int start = 0;
        if (missing[0] == 0)
        {
            if (replacing && Pending(ids[0]))
            {
                await Task.Run(() => ResolveRating(ids[0], token, null, null, cachedOnly: true), token);
                token.ThrowIfCancellationRequested();
                if (!Pending(ids[0]) && NeedsLabels(0)) refreshed();
            }
            if (NeedsWork(0))
            {
                if (replacing) await Task.Delay(225, token);
                await Task.Run(() => ResolveSlot(0), token);
            }
            token.ThrowIfCancellationRequested();
            refreshed();
            start++;
        }
        if (start == missing.Length) return;
        // A second selection before the first batch finished indicates ongoing
        // browsing. Leave time for its preview and the next navigation event.
        await Task.Delay(replacing ? 400 : 240, token);
        while (start < missing.Length)
        {
            int end = Math.Min(missing.Length, start + 5);
            await Task.Run(() =>
            {
                for (int i = start; i < end; i++) ResolveSlot(missing[i]);
            }, token);
            token.ThrowIfCancellationRequested();
            refreshed();
            start = end;
        }
    }

    public void Resolve(int id, CancellationToken token, PlayChart? notes = null) =>
        ResolveRating(id, token, notes, null);

    // Only skip speculative probes. A worker about to read a chart still checks
    // the cache in case a duplicate difficulty was rated in the meantime.
    internal void RestoreRating(int id, CancellationToken token)
    {
        ref byte missed = ref cacheMisses.Value[id];
        if (Volatile.Read(ref missed) != 0) return;
        if (!cache.KnownEmpty) ResolveRating(id, token, null, null, cachedOnly: true, batch: true);
        if (Pending(id)) Volatile.Write(ref missed, (byte)1);
    }

    internal void ResolveFilter(int id, CancellationToken token) =>
        ResolveRating(id, token, null, null, batch: true);

    public PlayChart Prepare(int id, CancellationToken token, PlayChart? loaded = null)
    {
        var playable = Playables.Get(id, token, loaded);
        ResolveRating(id, token, null, playable);
        return playable;
    }

    public ChartPattern? PatternFor(int id) =>
        Volatile.Read(ref recentPattern) is { } result && result.Id == id ? result.Value : null;

    public ChartOverview Overview(int id, CancellationToken token) =>
        ChartOverview.Build(Playables.Get(id, token), token);

    public (SectionStudy Chart, MissMap.Section[]? Misses) Study(int id, PressureCalculator? pressure,
        SongHistory history, ReplayStore store, CancellationToken token)
    {
        var chart = Playables.Get(id, token);
        var study = SectionStudy.Build(chart, mods, pressure, token);
        return (study, SectionHistory.Latest(history, store, index.Charts[id], chart, mods, token));
    }

    public PreviewAnalysis AnalyzePreview(int id, double durationMs, CancellationToken token, bool nsv = false,
        IDanEstimator? estimator = null)
    {
        var chart = Playables.Get(id, token);
        var stream = ResolveRating(id, token, null, chart, analyze: true);
        var view = nsv ? mods.With(ManiaModId.ConstantSpeed, true) : mods;
        var analysis = PreviewAnalysis.FromPlayable(chart, view, durationMs,
            stream == null ? CalculatorFor(id) : null, token, algorithm, Get(id)?.Difficulty, stream, estimator);
        token.ThrowIfCancellationRequested();
        Tags.Remember(id, analysis.Pattern);
        Volatile.Write(ref recentPattern, new(id, analysis.Pattern));
        return analysis;
    }

    private (PatternRows Rows, ChartPattern Pattern)? ResolveRating(int id, CancellationToken token, PlayChart? notes,
        PlayChart? playable, bool analyze = false, bool cachedOnly = false, bool batch = false)
    {
        (PatternRows Rows, ChartPattern Pattern)? stream = null;
        token.ThrowIfCancellationRequested();
        if (!Pending(id)) return null;
        SemaphoreSlim? gate = null;
        try
        {
            var chart = index.Charts[id];
            double? source = ImportedStars(id);
            string version = algorithm == StarAlgorithm.Osu
                ? (source?.ToString("R", System.Globalization.CultureInfo.InvariantCulture) ?? "v1") + "-" : "";
            if (algorithm == StarAlgorithm.Etterna)
                version = chart.Metadata.PlayKeys == 7 ? $"v515-thumb{LocalScore.SharedThumbRevision}-" : "v515-";
            if (SupportsMines(id)) version += "mines-";
            // Older entries may have missed native jumps, SPEEDS ramps or SP.
            if (chart.Metadata.Format is Core.ChartFormat.Malody or Core.ChartFormat.Etterna or Core.ChartFormat.Bms)
                version += "scroll2-";
            string? key = mods.IsEmpty
                ? $"{algorithm}-{version}{chart.Metadata.Format}-{chart.Metadata.Bms(autoScratch).Automatic}-{SongHistory.Identity(chart)}"
                : null;
            if (key != null && cache.Find(key, token) is { } saved)
            {
                if (Pending(id)) Publish(id, saved);
                return null;
            }
            if (cachedOnly) return null;
            // Only cold reads of the same chart wait on each other. A cache
            // sweep must not allocate a semaphore for every saved rating.
            var slot = LazyInitializer.EnsureInitialized(ref loading.Value[id], static () => new SemaphoreSlim(1, 1));
            slot.Wait(token);
            gate = slot;
            if (!Pending(id)) return null;
            var transformed = playable ?? (batch ? Playables.ForFilter(id, token) : Playables.Get(id, token, notes));
            ChartDifficulty difficulty;
            if (analyze || algorithm == StarAlgorithm.Etterna)
            {
                var measured = ChartDifficulty.Analyze(transformed, mods, token, algorithm, CalculatorFor(id));
                difficulty = measured.Difficulty;
                stream = (measured.Rows, measured.Pattern);
                token.ThrowIfCancellationRequested();
                Tags.Remember(id, measured.Pattern);
            }
            else difficulty = ChartDifficulty.Calculate(transformed, mods, token, algorithm);
            var rating = new SongRating(difficulty,
                transformed.EndMs, transformed.HasMines, transformed.ScrollProfile.HasSv)
            {
                Msd = algorithm == StarAlgorithm.Etterna ? stream?.Pattern.Msd : null
            };
            if (source is > 0 and var imported)
                rating = rating with { Difficulty = rating.Difficulty with { Stars = imported } };
            token.ThrowIfCancellationRequested();
            Publish(id, rating);
            if (key != null && (algorithm != StarAlgorithm.Etterna || rating.Msd != null)) cache.Store(key, rating, batch);
        }
        catch (Exception ex) when (ScanBuilder.FileError(ex) || ex is InvalidOperationException or FormatException or OverflowException)
        {
            // A deleted or corrupt file must not prevent browsing other difficulties.
            Volatile.Write(ref rows[id], unavailable);
            if (ImportedStars(id).HasValue) InvalidateViews();
        }
        finally
        {
            if (gate != null)
            {
                if (!Pending(id)) Volatile.Write(ref loading.Value[id], null);
                gate.Release();
            }
        }
        return stream;
    }
}
