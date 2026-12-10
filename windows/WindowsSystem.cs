using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PhoneBox;

record SystemState(int? Cpu, int? Ram, int? Disk, string Drive, int? Volume, bool? Muted);

sealed class WindowsSystem : IDisposable
{
    (ulong Idle, ulong Total)? previous;
    readonly DriveInfo drive = new(Path.GetPathRoot(Environment.SystemDirectory)!);
    IntPtr diskQuery;
    IntPtr diskIdle;

    public WindowsSystem()
    {
        if (PdhOpenQuery(null, IntPtr.Zero, out diskQuery) == 0 &&
            PdhAddEnglishCounter(diskQuery, @"\PhysicalDisk(_Total)\% Idle Time", IntPtr.Zero, out diskIdle) == 0)
            PdhCollectQueryData(diskQuery);
    }

    public SystemState Read()
    {
        int? cpu = null, ram = null, disk = null, volume = null;
        bool? muted = null;
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            var total = kernel + user;
            if (previous is { } prior && total > prior.Total)
                cpu = Percent(100 - 100.0 * (idle - prior.Idle) / (total - prior.Total));
            previous = (idle, total);
        }
        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (GlobalMemoryStatusEx(ref memory) && memory.TotalPhysical > 0)
            ram = Percent(100 - 100.0 * memory.AvailablePhysical / memory.TotalPhysical);

        if (diskIdle != IntPtr.Zero && PdhCollectQueryData(diskQuery) == 0 &&
            PdhGetFormattedCounterValue(diskIdle, 0x200, IntPtr.Zero, out var value) == 0 && value.Status <= 1)
            disk = Percent(100 - value.Value);

        try
        {
            (volume, muted) = UseAudio(audio =>
            {
                Marshal.ThrowExceptionForHR(audio.GetMasterVolumeLevelScalar(out var level));
                Marshal.ThrowExceptionForHR(audio.GetMute(out var isMuted));
                return (Percent(level * 100), isMuted);
            });
        }
        catch (COMException) { }
        return new(cpu, ram, disk, drive.Name.TrimEnd('\\'), volume, muted);
    }

    public (int Volume, bool Muted) Audio(string action) => UseAudio(audio =>
    {
        var context = Guid.Empty;
        if (action == "mute")
        {
            Marshal.ThrowExceptionForHR(audio.GetMute(out var muted));
            Marshal.ThrowExceptionForHR(audio.SetMute(!muted, ref context));
        }
        else
        {
            Marshal.ThrowExceptionForHR(audio.GetMasterVolumeLevelScalar(out var current));
            Marshal.ThrowExceptionForHR(audio.SetMasterVolumeLevelScalar(
                Math.Clamp(current + (action == "up" ? .05f : -.05f), 0f, 1f), ref context));
        }
        Marshal.ThrowExceptionForHR(audio.GetMasterVolumeLevelScalar(out var volume));
        Marshal.ThrowExceptionForHR(audio.GetMute(out var mutedAfter));
        return (Percent(volume * 100), mutedAfter);
    });

    public static void Open(string target)
    {
        var configuredObs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "obs-studio", "bin", "64bit", "obs64.exe");
        var path = target switch
        {
            "browser" => "http://127.0.0.1:43171/panel/demo.html",
            "explorer" => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
            "obs" => configuredObs,
            _ => target
        };
        var info = new ProcessStartInfo(path) { UseShellExecute = true };
        if (Path.IsPathFullyQualified(path))
        {
            if (!File.Exists(path)) throw new IOException("No se encontró el programa configurado.");
            info.WorkingDirectory = Path.GetDirectoryName(path)!;
        }
        using var process = Process.Start(info);
    }

    static T UseAudio<T>(Func<IAudioEndpointVolume, T> action)
    {
        var enumerator = (IDeviceEnumerator)Activator.CreateInstance(
            Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
        IDevice? device = null;
        object? endpoint = null;
        try
        {
            Marshal.ThrowExceptionForHR(enumerator.GetDefaultAudioEndpoint(0, 1, out device));
            var id = typeof(IAudioEndpointVolume).GUID;
            Marshal.ThrowExceptionForHR(device.Activate(ref id, 23, IntPtr.Zero, out endpoint));
            return action((IAudioEndpointVolume)endpoint);
        }
        finally
        {
            if (endpoint is not null) Marshal.ReleaseComObject(endpoint);
            if (device is not null) Marshal.ReleaseComObject(device);
            Marshal.ReleaseComObject(enumerator);
        }
    }

    static int Percent(double value) => (int)Math.Clamp(Math.Round(value), 0, 100);

    public void Dispose()
    {
        if (diskQuery != IntPtr.Zero) PdhCloseQuery(diskQuery);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus
    {
        public uint Length, Load;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile,
            TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }
    [StructLayout(LayoutKind.Explicit)]
    struct CounterValue
    {
        [FieldOffset(0)] public uint Status;
        [FieldOffset(8)] public double Value;
    }

    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhOpenQuery(string? source, IntPtr userData, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);
    [DllImport("pdh.dll")]
    static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, IntPtr type, out CounterValue value);

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, uint mask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice
    {
        [PreserveSig] int Activate(ref Guid id, uint context, IntPtr args, [MarshalAs(UnmanagedType.IUnknown)] out object endpoint);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float level, ref Guid context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
        [PreserveSig] int GetMasterVolumeLevel(out float level);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float level, ref Guid context);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float level);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
}
