using System.Runtime.InteropServices;

namespace PhoneBox;

// Tres búferes de 20 ms. Si la salida se retrasa, se descarta el audio nuevo.
sealed class WaveMonitor : IDisposable
{
    const uint Done = 1, WaveMapper = uint.MaxValue;
    static readonly uint HeaderSize = (uint)Marshal.SizeOf<Header>();
    readonly IntPtr output;
    readonly List<(IntPtr Header, IntPtr Data)> buffers = new(3);

    WaveMonitor(IntPtr output) { this.output = output; }

    internal static WaveMonitor? OpenEndpoint(string id)
    {
        const uint QuerySize = 0x0812, QueryId = 0x0811;
        for (uint index = 0, count = waveOutGetNumDevs(); index < count; index++)
        {
            var handle = (IntPtr)index;
            if (waveOutMessage(handle, QuerySize, out uint bytes, UIntPtr.Zero) != 0 || bytes < 2 || bytes > 4096)
                continue;
            var buffer = Marshal.AllocHGlobal((int)bytes);
            try
            {
                if (waveOutMessage(handle, QueryId, buffer, (UIntPtr)bytes) == 0 &&
                    id.Equals(Marshal.PtrToStringUni(buffer), StringComparison.OrdinalIgnoreCase))
                    return Open(index);
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        return null;
    }

    internal static WaveMonitor? Open() => Open(WaveMapper);

    static WaveMonitor? Open(uint outputId)
    {
        var format = new Format
        {
            Tag = 1, Channels = 1, SamplesPerSecond = UsbMicrophone.Rate,
            BytesPerSecond = UsbMicrophone.Rate * 2, BlockAlign = 2, Bits = 16
        };
        if (waveOutOpen(out var device, outputId, ref format, IntPtr.Zero, IntPtr.Zero, 0) != 0)
            return null;
        var player = new WaveMonitor(device);
        for (int index = 0; index < 3; index++)
        {
            var data = Marshal.AllocHGlobal(UsbMicrophone.FrameBytes);
            var header = Marshal.AllocHGlobal((int)HeaderSize);
            Marshal.StructureToPtr(new Header { Data = data, Length = UsbMicrophone.FrameBytes }, header, false);
            if (waveOutPrepareHeader(device, header, HeaderSize) != 0)
            {
                Marshal.FreeHGlobal(data);
                Marshal.FreeHGlobal(header);
                player.Dispose();
                return null;
            }
            player.buffers.Add((header, data));
        }
        return player;
    }

    internal bool Send(ReadOnlySpan<byte> pcm)
    {
        foreach (var buffer in buffers)
        {
            var header = Marshal.PtrToStructure<Header>(buffer.Header);
            const uint InQueue = 16;
            if ((header.Flags & InQueue) != 0 && (header.Flags & Done) == 0) continue;
            Marshal.Copy(pcm.ToArray(), 0, buffer.Data, pcm.Length);
            return waveOutWrite(output, buffer.Header, HeaderSize) == 0;
        }
        return true;
    }

    internal void Clear() => waveOutReset(output);

    public void Dispose()
    {
        Clear();
        foreach (var buffer in buffers)
        {
            waveOutUnprepareHeader(output, buffer.Header, HeaderSize);
            Marshal.FreeHGlobal(buffer.Header);
            Marshal.FreeHGlobal(buffer.Data);
        }
        buffers.Clear();
        waveOutClose(output);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    struct Format
    {
        internal ushort Tag, Channels;
        internal uint SamplesPerSecond, BytesPerSecond;
        internal ushort BlockAlign, Bits, ExtraBytes;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Header
    {
        internal IntPtr Data;
        internal uint Length, Recorded;
        internal UIntPtr User;
        internal uint Flags, Loops;
        internal IntPtr Next;
        internal UIntPtr Reserved;
    }

    [DllImport("winmm.dll")] static extern uint waveOutGetNumDevs();
    [DllImport("winmm.dll")] static extern uint waveOutMessage(IntPtr device, uint message, out uint value, UIntPtr size);
    [DllImport("winmm.dll")] static extern uint waveOutMessage(IntPtr device, uint message, IntPtr buffer, UIntPtr size);
    [DllImport("winmm.dll")] static extern uint waveOutOpen(out IntPtr output, uint device,
        ref Format format, IntPtr callback, IntPtr instance, uint flags);
    [DllImport("winmm.dll")] static extern uint waveOutPrepareHeader(IntPtr output, IntPtr header, uint size);
    [DllImport("winmm.dll")] static extern uint waveOutWrite(IntPtr output, IntPtr header, uint size);
    [DllImport("winmm.dll")] static extern uint waveOutReset(IntPtr output);
    [DllImport("winmm.dll")] static extern uint waveOutUnprepareHeader(IntPtr output, IntPtr header, uint size);
    [DllImport("winmm.dll")] static extern uint waveOutClose(IntPtr output);
}
