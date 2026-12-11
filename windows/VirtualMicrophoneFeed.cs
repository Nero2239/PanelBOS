using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using Microsoft.Win32.SafeHandles;

namespace PhoneBox;

// Entrega PCM al destino de micrófono elegido para la sesión USB.
sealed class VirtualMicrophoneFeed : IDisposable
{
    static readonly Guid InterfaceId = new("19339879-3928-44DC-A428-51F352043E20");
    static readonly Guid Properties = new("9EAEDF97-E843-4040-A16A-1585A2CD2C1D");
    const uint KsProperty = 0x002F0003, Set = 2, Present = 0;
    const uint OpenExisting = 3, ReadWrite = 0xC0000000, ShareReadWrite = 3;
    readonly Channel<Frame> frames = Channel.CreateBounded<Frame>(new BoundedChannelOptions(2)
    {
        FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true
    });
    internal const string SteamDeviceName = "Steam Streaming Microphone";
    int sessionCounter, activeSession;
    bool useSteam;
    volatile string state = "En espera del audio USB";

    readonly record struct Frame(int Session, byte[]? Pcm);

    internal VirtualMicrophoneFeed() => _ = Task.Run(Forward);

    internal string Status => state;

    internal void Start(bool steam)
    {
        useSteam = steam;
        state = steam ? "Buscando el micrófono de Steam…" : "Buscando Micrófono PhoneBox…";
        Volatile.Write(ref activeSession, Interlocked.Increment(ref sessionCounter));
    }

    internal void Send(ReadOnlySpan<byte> pcm)
    {
        int session = Volatile.Read(ref activeSession);
        if (session != 0) frames.Writer.TryWrite(new(session, pcm.ToArray()));
    }

    internal void Stop()
    {
        Volatile.Write(ref activeSession, 0);
        frames.Writer.TryWrite(new(0, null));
        state = "En espera del audio USB";
    }

    async Task Forward()
    {
        int openedSession = 0, previous = 0;
        SafeFileHandle? device = null;
        WaveMonitor? steam = null;
        var request = new byte[24];
        Properties.TryWriteBytes(request);
        BinaryPrimitives.WriteUInt32LittleEndian(request.AsSpan(20), Set);
        var output = new byte[UsbMicrophone.FrameBytes * 3];
        try
        {
            await foreach (var frame in frames.Reader.ReadAllAsync())
            {
                int session = Volatile.Read(ref activeSession);
                if (openedSession != session)
                {
                    Close(device, request);
                    steam?.Dispose();
                    device = null;
                    steam = null;
                    openedSession = session;
                    previous = 0;
                    if (session != 0 && useSteam)
                    {
                        steam = OpenSteam();
                        Report(session, steam is null ? "El par de audio de Steam no está disponible" : "Micrófono de Steam listo");
                    }
                    else if (session != 0)
                    {
                        device = FindDevice();
                        Report(session, device is null ? "Micrófono PhoneBox no disponible" : "Dispositivo PhoneBox listo");
                    }
                }
                if (frame.Session != session || frame.Pcm is null || session != Volatile.Read(ref activeSession)) continue;
                if (steam is not null)
                {
                    if (steam.Send(frame.Pcm))
                        Report(session, "Enviando a Steam Streaming Microphone");
                    else
                    {
                        steam.Dispose();
                        steam = null;
                        Report(session, "Steam no aceptó audio. Reinicia la transmisión USB.");
                    }
                    continue;
                }
                if (device is null) continue;
                previous = Resample(frame.Pcm, output, previous);
                BinaryPrimitives.WriteUInt32LittleEndian(request.AsSpan(16), 0);
                if (DeviceIoControl(device, KsProperty, request, request.Length, output, output.Length, out _, IntPtr.Zero))
                    Report(session, "Enviando a Micrófono PhoneBox");
                else
                {
                    Close(device, request);
                    device = null;
                    Report(session, "El dispositivo no aceptó audio. Reinicia la transmisión USB.");
                }
            }
        }
        finally
        {
            steam?.Dispose();
            Close(device, request);
        }
    }

    static WaveMonitor? OpenSteam()
    {
        var playback = WindowsSystem.FindAudioEndpoint(0, SteamDeviceName);
        return playback is not null && WindowsSystem.FindAudioEndpoint(1, SteamDeviceName) is not null
            ? WaveMonitor.OpenEndpoint(playback)
            : null;
    }

    void Report(int session, string description)
    {
        if (session == Volatile.Read(ref activeSession)) state = description;
    }

    static int Resample(byte[] pcm, byte[] output, int previous)
    {
        for (int position = 0; position < pcm.Length; position += 2)
        {
            int current = BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(position));
            for (int step = 1; step <= 3; step++)
            {
                short value = (short)(previous + (current - previous) * step / 3);
                BinaryPrimitives.WriteInt16LittleEndian(output.AsSpan(position * 3 + (step - 1) * 2), value);
            }
            previous = current;
        }
        return previous;
    }

    static void Close(SafeFileHandle? device, byte[] request)
    {
        if (device is null) return;
        using (device)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(request.AsSpan(16), 1);
            var unused = new byte[sizeof(uint)];
            DeviceIoControl(device, KsProperty, request, request.Length, unused, unused.Length, out _, IntPtr.Zero);
        }
    }

    static SafeFileHandle? FindDevice()
    {
        const uint BufferSmall = 0x1A;
        var category = InterfaceId;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            if (CM_Get_Device_Interface_List_SizeW(out uint length, ref category, null, Present) != 0 ||
                length < 2 || length > 65536) return null;
            var names = new char[length];
            uint result = CM_Get_Device_Interface_ListW(ref category, null, names, length, Present);
            if (result == BufferSmall) continue;
            if (result != 0) return null;
            foreach (string name in new string(names).Split('\0', StringSplitOptions.RemoveEmptyEntries))
            {
                var handle = CreateFileW(name, ReadWrite, ShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
                if (!handle.IsInvalid) return handle;
                handle.Dispose();
            }
            return null;
        }
        return null;
    }

    public void Dispose()
    {
        Stop();
        frames.Writer.TryComplete();
    }

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern uint CM_Get_Device_Interface_List_SizeW(out uint size, ref Guid category, string? device, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern uint CM_Get_Device_Interface_ListW(ref Guid category, string? device, [Out] char[] paths, uint size, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool DeviceIoControl(SafeFileHandle device, uint control, [In] byte[] request, int requestLength,
        [In, Out] byte[] data, int length, out uint returned, IntPtr overlapped);
}
