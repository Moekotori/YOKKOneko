using System;
using System.Runtime.InteropServices;
using System.Threading;
using DirectShowLib;

namespace YokkoNeko.Windows.Video;

// DirectShow pushes frames. Keep one borrowed pointer alive until the video
// worker copies it into its existing pool. Stop always unblocks the producer
// before the worker calls a graph method that can wait for the streaming thread.
[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
internal sealed class MpegSamples : ISampleGrabberCB
{
    private readonly object gate = new();
    private bool stopped;
    private IntPtr source;
    private int size;
    private double time;

    public int SampleCB(double sampleTime, IMediaSample sample) => 0;

    public int BufferCB(double sampleTime, IntPtr buffer, int length)
    {
        lock (gate)
        {
            if (stopped || buffer == IntPtr.Zero) return 0;
            source = buffer;
            size = length;
            time = sampleTime * 1000;
            Monitor.Pulse(gate);
            while (!stopped && source != IntPtr.Zero) Monitor.Wait(gate);
            return 0;
        }
    }

    public bool TryCopy(byte[] destination, out double timestamp)
    {
        lock (gate)
        {
            if (!stopped && source == IntPtr.Zero) Monitor.Wait(gate, 20);
            timestamp = time;
            if (stopped || source == IntPtr.Zero) return false;
            try
            {
                if (size != destination.Length) throw new System.IO.InvalidDataException("issue.video.frame_size");
                Marshal.Copy(source, destination, 0, size);
                return true;
            }
            finally
            {
                source = IntPtr.Zero;
                Monitor.Pulse(gate);
            }
        }
    }

    public void Stop()
    {
        lock (gate)
        {
            stopped = true;
            source = IntPtr.Zero;
            Monitor.PulseAll(gate);
        }
    }
}
