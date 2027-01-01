using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using DirectShowLib;
using YokkoNeko.Runtime.Play;
using static DirectShowLib.DsError;

namespace YokkoNeko.Windows.Video;

// Older BMS sets often contain MPEG-1 system streams that Source Reader
// rejects. Connect only the system video filters, without an audio decoder,
// default renderer, filter discovery, or independent presentation clock.
[SupportedOSPlatform("windows")]
internal sealed class MpegVideo : IVideoDecoder
{
    private readonly IGraphBuilder graph = (IGraphBuilder)new FilterGraph();
    private readonly List<IBaseFilter> filters = [];
    private readonly ISampleGrabber grabber;
    private MpegSamples? sink;
    private readonly double frameMs;
    private bool disposed;
    public int Width { get; }
    public int Height { get; }
    public bool BottomUp { get; }
    public double DurationMs { get; }

    internal MpegVideo(string path)
    {
        try
        {
            var source = Add(new AsyncReader(), "File");
            ThrowExceptionForHR(((IFileSourceFilter)source).Load(path, null));
            var splitter = Add(new MPEG1Splitter(), "MPEG-1");
            var decoder = Add(new CMpegVideoCodec(), "Video");
            var samples = Add(new SampleGrabber(), "Frames");
            var output = Add(new NullRenderer(), "Discard");
            grabber = (ISampleGrabber)samples;
            ThrowExceptionForHR(grabber.SetMediaType(new AMMediaType
            {
                majorType = MediaType.Video, subType = MediaSubType.RGB32, formatType = FormatType.VideoInfo
            }));
            Connect(source, splitter);
            Connect(splitter, decoder);
            Connect(decoder, samples);
            Connect(samples, output);
            var format = new AMMediaType();
            try
            {
                ThrowExceptionForHR(grabber.GetConnectedMediaType(format));
                if (format.formatType != FormatType.VideoInfo || format.subType != MediaSubType.RGB32 ||
                    format.formatSize < Marshal.SizeOf<VideoInfoHeader>() || format.formatPtr == IntPtr.Zero)
                    throw new InvalidDataException("issue.video.format");
                var info = Marshal.PtrToStructure<VideoInfoHeader>(format.formatPtr)!;
                Width = info.BmiHeader.Width;
                Height = Math.Abs(info.BmiHeader.Height);
                BottomUp = info.BmiHeader.Height > 0;
                if (Width is <= 0 or > 1920 || Height is <= 0 or > 1080 || info.BmiHeader.BitCount != 32)
                    throw new InvalidDataException("issue.video.size");
                frameMs = info.AvgTimePerFrame > 0 ? info.AvgTimePerFrame / 10000d : 1000d / 30;
            }
            finally { DsUtils.FreeAMMediaType(format); }
            ThrowExceptionForHR(((IMediaFilter)graph).SetSyncSource(null));
            // The MPEG-1 splitter reports the timestamp of the last sample.
            DurationMs = ((IMediaSeeking)graph).GetDuration(out long ticks) >= 0 && ticks > 0
                ? ticks / 10000d + frameMs : double.PositiveInfinity;
        }
        catch { Dispose(); throw; }
    }

    private IBaseFilter Add(object instance, string name)
    {
        var filter = (IBaseFilter)instance;
        filters.Add(filter);
        ThrowExceptionForHR(graph.AddFilter(filter, name));
        return filter;
    }

    private void Connect(IBaseFilter from, IBaseFilter to)
    {
        var input = DsFindPin.ByDirection(to, PinDirection.Input, 0);
        if (input == null) throw new InvalidDataException("issue.video.format");
        try
        {
            for (int i = 0; i < 16; i++)
            {
                var output = DsFindPin.ByDirection(from, PinDirection.Output, i);
                if (output == null) break;
                try { if (graph.ConnectDirect(output, input, null) >= 0) return; }
                finally { Marshal.ReleaseComObject(output); }
            }
            throw new InvalidDataException("issue.video.format");
        }
        finally { Marshal.ReleaseComObject(input); }
    }

    public bool Seek(double timeMs)
    {
        Stop();
        if (timeMs >= DurationMs) return false;
        ThrowExceptionForHR(((IMediaSeeking)graph).SetPositions(new DsLong((long)(Math.Max(0, timeMs) * 10000)),
            AMSeekingSeekingFlags.AbsolutePositioning, null, AMSeekingSeekingFlags.NoPositioning));
        return true;
    }

    public bool Read(byte[] pixels, out double timeMs, out double durationMs)
    {
        if (sink == null)
        {
            sink = new();
            ThrowExceptionForHR(grabber.SetCallback(sink, 1));
            ThrowExceptionForHR(((IMediaControl)graph).Run());
        }
        durationMs = frameMs;
        var events = (IMediaEvent)graph;
        for (int i = 0; i < 50; i++)
        {
            if (sink.TryCopy(pixels, out double at))
            {
                // Seeking while stopped makes this graph deliver absolute sample
                // times. Round away the sub-tick residual of a 90 kHz PTS at zero.
                timeMs = at < .01 ? 0 : at;
                return true;
            }
            while (events.GetEvent(out var code, out var a, out var b, 0) >= 0)
            {
                events.FreeEventParams(code, a, b);
                if (code == EventCode.Complete) { timeMs = 0; return false; }
                if (code is EventCode.ErrorAbort or EventCode.UserAbort)
                    throw new InvalidDataException("issue.video.decode");
            }
        }
        throw new InvalidDataException("issue.video.empty");
    }

    private void Stop()
    {
        if (sink == null) return;
        sink.Stop();
        ((IMediaControl)graph).Stop();
        grabber.SetCallback(null, 1);
        sink = null;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Stop();
        foreach (var filter in filters) Marshal.ReleaseComObject(filter);
        filters.Clear();
        Marshal.ReleaseComObject(graph);
    }
}
