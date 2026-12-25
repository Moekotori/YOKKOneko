namespace YokkoNeko.Runtime.Play;

// A decoder belongs to the video worker. It never owns a playback clock or
// requests an audio stream. Pixels are packed BGRX in the reported row order.
public interface IVideoDecoder : IDisposable
{
    int Width { get; }
    int Height { get; }
    bool BottomUp { get; }
    // False means beyond the last sample. The decoder can still be rewound.
    bool Seek(double timeMs);
    bool Read(byte[] pixels, out double timeMs, out double durationMs);
}

public readonly record struct VideoFrame(byte[] Pixels, int Width, int Height, bool BottomUp,
    double TimeMs, double DurationMs);

public sealed class VideoFrames : IDisposable
{
    private readonly object gate = new();
    private readonly Queue<VideoFrame> ready = new(3);
    private readonly Stack<byte[]> free = new(3);
    private readonly Thread worker;
    private byte[]? displayed;
    private bool stopped, eof, visible;
    private int revision;
    private double target, end;
    public string? Error { get; private set; }

    public VideoFrames(Func<IVideoDecoder> open)
    {
        worker = new Thread(() => Decode(open))
        {
            IsBackground = true, Name = "Storyboard video", Priority = ThreadPriority.BelowNormal
        };
        worker.Start();
    }

    // The returned buffer remains borrowed until the next call. A null frame
    // with a true result means the GPU still holds the most recent frame.
    public bool Present(double ms, out VideoFrame? update)
    {
        update = null;
        lock (gate)
        {
            if (stopped) return false;
            bool wake = false;
            if (displayed != null)
            {
                free.Push(displayed);
                displayed = null;
                wake = true;
            }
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
            return ms >= 0 && visible && !(eof && ready.Count == 0 && ms >= end);
        }
    }

    private void Decode(Func<IVideoDecoder> open)
    {
        try
        {
            using var decoder = open();
            int width = decoder.Width, height = decoder.Height;
            if (width <= 0 || height <= 0 || (long)width * height > 1920 * 1080)
                throw new InvalidDataException("Video dimensions exceed the frame budget.");
            int current = 0;
            for (int i = 0; i < 3; i++)
            {
                byte[] bytes = new byte[width * height * 4];
                lock (gate) free.Push(bytes);
            }
            while (true)
            {
                double seek;
                byte[] bytes;
                lock (gate)
                {
                    while (!stopped && (eof || free.Count == 0)) Monitor.Wait(gate);
                    if (stopped) return;
                    bytes = free.Pop();
                    seek = current == revision ? -1 : target;
                    current = revision;
                }
                // No media calls while holding the presentation lock.
                double time = 0, duration = 0;
                bool read = (seek < 0 || decoder.Seek(seek)) && decoder.Read(bytes, out time, out duration);
                lock (gate)
                {
                    if (stopped) return;
                    if (current != revision || !read || time + duration < target - 100)
                    {
                        free.Push(bytes);
                        if (current == revision && !read) eof = true;
                    }
                    else ready.Enqueue(new(bytes, width, height, decoder.BottomUp, time, duration));
                }
            }
        }
        catch (Exception e)
        {
            lock (gate) { Error = e.Message; stopped = true; }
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
