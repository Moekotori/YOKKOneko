using YokkoNeko.Core.Storyboards;
using YokkoNeko.Import;

internal static class BgaGifChecks
{
    public static void Run()
    {
        // A 2x1 canvas, global black/red/green/blue table, repeat once after the first pass.
        using var file = new MemoryStream();
        file.Write("GIF89a"u8);
        file.Write([2, 0, 1, 0, 0x81, 0, 0, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255]);
        file.Write([0x21, 0xff, 11]);
        file.Write("NETSCAPE2.0"u8);
        file.Write([3, 1, 1, 0, 0]);
        void Frame(byte x, int color, int disposal, byte delay)
        {
            file.Write([0x21, 0xf9, 4, (byte)(disposal * 4 + 1), delay, 0, 0, 0]);
            file.Write([0x2c, x, 0, 0, 0, 1, 0, 1, 0, 0, 2, 2, (byte)(0x44 + color * 8), 1, 0]);
        }
        Frame(0, 1, 1, 5);
        Frame(1, 2, 3, 10);
        Frame(0, 3, 2, 15);
        Frame(1, 1, 1, 20);
        file.WriteByte(0x3b);
        var data = file.ToArray();
        var gif = BgaGif.Decode(data, 8, default);
        if (gif.Rgba is not [[255,0,0,255, 0,0,0,0], [255,0,0,255, 0,255,0,255],
            [0,0,255,255, 0,0,0,0], [0,0,0,0, 255,0,0,255]]) throw new Exception("GIF disposal or transparency");
        if (gif.Timing.FrameAt(49) != 0 || gif.Timing.FrameAt(50) != 1 || gif.Timing.FrameAt(150) != 2 ||
            gif.Timing.FrameAt(500) != 0 || gif.Timing.FrameAt(1000) != 3 ||
            BgaGif.Decode(data, 4, default).Rgba.Length != 1) throw new Exception("GIF timing and budget");
        try { BgaGif.Decode(data.AsSpan(0, data.Length - 4), 8, default); throw new Exception("truncated GIF"); }
        catch (InvalidDataException) { }
        var chart = ChartReader.ReadPlayable("#BPM 120\n#BMP01 test.gif\n#00004:0101\n#0000B:00FF0000\n#00111:01"u8, ".bms");
        var player = new StoryboardPlayer(chart.Storyboard!);
        if (player.DrawBga(550) is not [{ At: 500, OriginMs: 0 }] ||
            player.DrawBga(1050) is not [{ OriginMs: 1000 }]) throw new Exception("GIF style versus asset reset");
        Console.WriteLine("PASS: GIF disposal, transparency, frame delays, loops, budget and SWBGA input");
    }
}
