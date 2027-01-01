using YokkoNeko.Core.Storyboards;

namespace YokkoNeko.Runtime.Play;

// A decoder belongs to the video worker. It never owns a playback clock or
// requests an audio stream. Pixels are packed BGRX in the reported row order.
public interface IVideoDecoder : IDisposable
{
    int Width { get; }
    int Height { get; }
    int SourceWidth => Width;
    int SourceHeight => Height;
    double DurationMs => double.PositiveInfinity;
    bool BottomUp { get; }
    // False means beyond the last sample. The decoder can still be rewound.
    bool Seek(double timeMs);
    bool Read(byte[] pixels, out double timeMs, out double durationMs);
}

public readonly record struct VideoFrame(byte[] Pixels, int Width, int Height, bool BottomUp,
    double TimeMs, double DurationMs, int SourceWidth, int SourceHeight, double ClipDurationMs);

public sealed class VideoFrames : IDisposable
{
    private readonly object gate = new();
    private readonly Queue<VideoFrame> ready = new(3);
    private readonly Stack<byte[]> free = new(3);
    // Worker-owned storage survives frequent same-resolution cuts.
    private readonly byte[][] buffers = new byte[3][];
    private readonly Thread worker;
    private byte[]? displayed;
    private bool stopped, eof, visible;
    private int revision, selected, stream;
    private double target, end, durationMs, frameMs;
    public string? Error { get; private set; }

    public VideoFrames(Func<IVideoDecoder> open) : this(_ => open(), 0) { }

    internal VideoFrames(Func<int, IVideoDecoder> open, int first)
    {
        selected = first;
        worker = new Thread(() => Decode(open))
        {
            IsBackground = true, Name = "Storyboard video", Priority = ThreadPriority.BelowNormal
        };
        worker.Start();
    }

    internal void Select(int index)
    {
        lock (gate)
        {
            if (selected == index && !visible) return;
            if (selected == index)
            {
                revision++;
                while (ready.TryDequeue(out var old)) free.Push(old.Pixels);
            }
            else
            {
                selected = index;
                stream++;
                durationMs = frameMs = 0;
                ready.Clear();
                free.Clear();
                displayed = null;
            }
            target = end = 0;
            visible = eof = false;
            Error = null;
            Monitor.Pulse(gate);
        }
    }

    // The returned buffer remains borrowed until the next call. A null frame
    // with a true result means the GPU still holds the most recent frame.
    public bool Present(double ms, out VideoFrame? update, bool loop = false, BgaPlayback playback = default)
    {
        update = null;
        lock (gate)
        {
            if (stopped || (playback.RequiresFrameDuration && frameMs <= 0) ||
                (playback.HoldLast || loop) && durationMs <= 0) return false;
            bool wake = false;
            if (displayed != null)
            {
                free.Push(displayed);
                displayed = null;
                wake = true;
            }
            ms = playback.Position(ms, frameMs, durationMs, loop);
            double at = Math.Max(0, ms);
            if (at < target - .5 || at > target + 750)
            {
                revision++;
                while (ready.TryDequeue(out var old)) free.Push(old.Pixels);
                visible = eof = false;
                wake = true;
            }
            target = at;
            while (ready.TryPeek(out var next) && next.TimeMs <= ms)
            {
                if (displayed != null) free.Push(displayed);
                update = ready.Dequeue();
                displayed = next.Pixels;
                end = next.TimeMs + next.DurationMs;
                visible = wake = true;
            }
            if (wake) Monitor.Pulse(gate);
            return ms >= 0 && visible && (playback.HoldLast || !eof || ready.Count != 0 || ms < end);
        }
    }

    private void Decode(Func<int, IVideoDecoder> open)
    {
        while (true)
        {
            int index, generation;
            lock (gate)
            {
                if (stopped) return;
                index = selected;
                generation = stream;
            }
            try { ReadClip(open, index, generation); }
            catch (Exception e)
            {
                lock (gate)
                {
                    if (stream != generation) continue;
                    Error = e.Message;
                    visible = false;
                    ready.Clear();
                    while (!stopped && stream == generation) Monitor.Wait(gate);
                }
            }
        }
    }

    private void ReadClip(Func<int, IVideoDecoder> open, int index, int generation)
    {
        using var decoder = open(index);
        int width = decoder.Width, height = decoder.Height;
        int sourceWidth = decoder.SourceWidth, sourceHeight = decoder.SourceHeight;
        double clipDuration = decoder.DurationMs;
        if (width <= 0 || height <= 0 || (long)width * height > 1920 * 1080)
            throw new InvalidDataException("issue.video.budget");
        int current;
        lock (gate)
        {
            if (stopped || generation != stream) return;
            durationMs = clipDuration;
            current = target == 0 ? revision : revision - 1;
            free.Clear();
        }
        for (int i = 0; i < buffers.Length; i++)
        {
            int length = width * height * 4;
            if (buffers[i]?.Length != length) buffers[i] = new byte[length];
            lock (gate)
            {
                if (stopped || generation != stream) return;
                free.Push(buffers[i]);
            }
        }
        double lastEnd = 0;
        while (true)
        {
            double seek;
            byte[] bytes;
            lock (gate)
            {
                while (!stopped && generation == stream && (eof || free.Count == 0)) Monitor.Wait(gate);
                if (stopped || generation != stream) return;
                bytes = free.Pop();
                seek = current == revision ? -1 : target;
                current = revision;
            }
            // No media calls while holding the presentation lock.
            double time = 0, duration = 0;
            bool read = (seek < 0 || decoder.Seek(seek)) && decoder.Read(bytes, out time, out duration);
            lock (gate)
            {
                if (stopped || generation != stream) return;
                if (read)
                {
                    if (frameMs <= 0) frameMs = duration;
                    lastEnd = time + duration;
                }
                else if (seek < 0 && lastEnd > 0 && !double.IsFinite(durationMs))
                    durationMs = lastEnd;
                if (current != revision || !read || time + duration < target - 100)
                {
                    free.Push(bytes);
                    if (current == revision && !read) eof = true;
                }
                else ready.Enqueue(new(bytes, width, height, decoder.BottomUp, time, duration,
                    sourceWidth, sourceHeight, clipDuration));
            }
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            stopped = true;
            Monitor.Pulse(gate);
        }
        worker.Join();
    }
}
