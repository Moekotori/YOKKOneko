using YokkoNeko.Core.Play;

internal static class DenseScrollChecks
{
    public static void Run()
    {
        // Seven-note chords every 100 ms. Alternate taps and holds across
        // frequent SV changes, including an extended slow section.
        var notes = new List<Note>();
        var changes = new List<ScrollChange>();
        for (int row = 0; row < 1500; row++)
        {
            int at = 100 * row;
            changes.Add(new(at + .25, row is >= 845 and < 870 ? .08 : .5 + row % 5 * .375));
            for (int lane = 0; lane < 7; lane++)
                notes.Add(new(lane, at, at + ((row + lane) % 2 == 0 ? 75 : 0)));
        }
        var chart = new PlayChart(7, notes, new ChartTiming([], [new ScrollTrack(1, changes)]));
        foreach (bool constant in new[] { false, true })
        {
            var view = new ScrollView(chart, constant);
            Verify(chart, view, 1499, 1.5);
            Verify(chart, view, 0, .7);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int row = 840; row < 880; row++)
                Verify(chart, view, row, row % 2 == 0 ? 2.75 : .65);
            if (GC.GetAllocatedBytesForCurrentThread() != before)
                throw new Exception("7K visibility and projection must reuse their buffers");
        }
        Console.WriteLine("Dense 7K scroll, held tails, speed changes and rewinds passed");
    }

    private static void Verify(PlayChart chart, ScrollView view, int row, double speed)
    {
        const float upper = 924.5f;
        view.BeginFrame(row * 100 + 31.25, speed, -195.5, upper);
        for (int lane = 0; lane < 7; lane++)
        {
            var notes = chart.Lane(lane);
            int first = notes[row].IsHold ? row : row + 1;
            var visible = view.VisibleNotes(lane, first, row + 1);
            int next = first;
            foreach (int index in visible)
            {
                bool held = index == row;
                var direct = view.Project(notes[index], held);
                if (index != next++ || direct.Head > upper || view.Project(lane, index, held) != direct)
                    throw new Exception("7K cached position or lane order changed");
            }
            if (next < notes.Length && view.Project(notes[next], next == row).Head <= upper)
                throw new Exception("Visible 7K note was omitted");
        }
    }
}
