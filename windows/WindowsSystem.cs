using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PhoneBox;

record SystemState(int? Cpu, int? Ram, int? Disk, string Drive, int? Volume, bool? Muted, int? MicGain = null, int? Gpu = null,
    double? RamUsedGiB = null, double? RamTotalGiB = null, bool CanSleep = false, bool? MicMuted = null);

sealed class WindowsSystem : IDisposable
{
    (ulong Idle, ulong Total)? previous;
    readonly DriveInfo drive = new(Path.GetPathRoot(Environment.SystemDirectory)!);
    IntPtr diskQuery;
    IntPtr diskIdle;
    readonly GpuUsage gpu = new();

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
        int? micGain = null;
        double? ramUsed = null, ramTotal = null;
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            var total = kernel + user;
            if (previous is { } prior && total > prior.Total)
                cpu = Percent(100 - 100.0 * (idle - prior.Idle) / (total - prior.Total));
            previous = (idle, total);
        }
        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (GlobalMemoryStatusEx(ref memory) && memory.TotalPhysical > 0)
        {
            ram = Percent(100 - 100.0 * memory.AvailablePhysical / memory.TotalPhysical);
            ramTotal = Math.Round(memory.TotalPhysical / 1073741824.0, 1);
            ramUsed = Math.Round((memory.TotalPhysical - memory.AvailablePhysical) / 1073741824.0, 1);
        }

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
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException) { }
        // Leer ambos valores sobre la misma entrada, incluso si cambia la predeterminada.
        bool? micMuted = null;
        try
        {
            UseAudio(audio =>
            {
                try { micGain = ReadLevel(audio); }
                catch (Exception ex) when (ex is COMException or UnauthorizedAccessException) { }
                micMuted = ReadMicMute(audio);
                return true;
            }, flow: 1);
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException) { }
        return new(cpu, ram, disk, drive.Name.TrimEnd('\\'), volume, muted, micGain, gpu.Read(),
            ramUsed, ramTotal, IsPwrSuspendAllowed(), micMuted);
    }

    public (int Volume, bool Muted) Audio(string action, int? level = null) => UseAudio(audio =>
    {
        var context = Guid.Empty;
        if (action == "mute")
        {
            Marshal.ThrowExceptionForHR(audio.GetMute(out var muted));
            Marshal.ThrowExceptionForHR(audio.SetMute(!muted, ref context));
        }
        else if (level is { } absolute)
            Marshal.ThrowExceptionForHR(audio.SetMasterVolumeLevelScalar(absolute / 100f, ref context));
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

    static bool ReadMicMute(IAudioEndpointVolume audio)
    {
        Marshal.ThrowExceptionForHR(audio.GetMute(out var muted));
        return muted;
    }

    public bool? ToggleMicMute() => UseAudio<bool?>(audio =>
    {
        var before = ReadMicMute(audio);
        var context = Guid.Empty;
        Marshal.ThrowExceptionForHR(audio.SetMute(!before, ref context));
        var after = ReadMicMute(audio);
        return after == before ? null : after;
    }, flow: 1);

    public int AdjustMic(int level) => UseAudio(audio =>
    {
        var context = Guid.Empty;
        Marshal.ThrowExceptionForHR(audio.SetMasterVolumeLevelScalar(level / 100f, ref context));
        return ReadLevel(audio);
    }, flow: 1);

    static int ReadLevel(IAudioEndpointVolume audio)
    {
        Marshal.ThrowExceptionForHR(audio.GetMasterVolumeLevelScalar(out var level));
        return Percent(level * 100);
    }

    public static void Sleep()
    {
        if (!IsPwrSuspendAllowed() || !Application.SetSuspendState(PowerState.Suspend, false, false))
            throw new IOException("Windows no permitió suspender esta PC.");
    }

    public static void Open(string target)
    {
        var configuredObs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "obs-studio", "bin", "64bit", "obs64.exe");
        var path = target switch
        {
            "browser" => "http://127.0.0.1:43171/panel/demo.html",
            "explorer" => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
            "obs" => configuredObs,
            "windows-camera" => "microsoft.windows.camera:",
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

    static T UseAudio<T>(Func<IAudioEndpointVolume, T> action, int flow = 0) => UseEndpoint(flow, action);

    internal static TResult UseEndpoint<TEndpoint, TResult>(int flow, Func<TEndpoint, TResult> action)
    {
        var enumerator = NewEnumerator();
        IDevice? device = null;
        object? endpoint = null;
        try
        {
            Marshal.ThrowExceptionForHR(enumerator.GetDefaultAudioEndpoint(flow, 1, out device));
            var id = typeof(TEndpoint).GUID;
            Marshal.ThrowExceptionForHR(device.Activate(ref id, 23, IntPtr.Zero, out endpoint));
            return action((TEndpoint)endpoint);
        }
        finally
        {
            if (endpoint is not null) Marshal.ReleaseComObject(endpoint);
            if (device is not null) Marshal.ReleaseComObject(device);
            Marshal.ReleaseComObject(enumerator);
        }
    }

    internal static string? FindAudioEndpoint(int flow, string deviceName)
    {
        var enumerator = NewEnumerator();
        try
        {
            Marshal.ThrowExceptionForHR(enumerator.EnumAudioEndpoints(flow, 1, out var devices));
            try
            {
                Marshal.ThrowExceptionForHR(devices.GetCount(out uint count));
                string? match = null;
                for (uint index = 0; index < count; index++)
                {
                    if (devices.Item(index, out var device) < 0) continue;
                    try
                    {
                        if (!HasInterfaceName(device, deviceName)) continue;
                        if (match is not null) return null;
                        Marshal.ThrowExceptionForHR(device.GetId(out match));
                    }
                    finally { Marshal.ReleaseComObject(device); }
                }
                return match;
            }
            finally { Marshal.ReleaseComObject(devices); }
        }
        catch (COMException) { return null; }
        finally { Marshal.ReleaseComObject(enumerator); }
    }

    static IDeviceEnumerator NewEnumerator() => (IDeviceEnumerator)Activator.CreateInstance(
        Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;

    static bool HasInterfaceName(IDevice device, string name)
    {
        if (device.OpenPropertyStore(0, out var properties) < 0) return false;
        try
        {
            // PKEY_DeviceInterface_FriendlyName identifies the interface without localizing the speaker or mic label.
            var key = new PropertyKey
            {
                Format = new Guid("026E516E-B814-414B-83CD-856D6FEF4822"), Id = 2
            };
            if (properties.GetValue(ref key, out var value) < 0) return false;
            try
            {
                return value.Type == 31 && name.Equals(Marshal.PtrToStringUni(value.Pointer), StringComparison.OrdinalIgnoreCase);
            }
            finally { PropVariantClear(ref value); }
        }
        finally { Marshal.ReleaseComObject(properties); }
    }

    internal static int Percent(double value) => (int)Math.Clamp(Math.Round(value), 0, 100);

    public void Dispose()
    {
        gpu.Dispose();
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

    [DllImport("powrprof.dll")] [return: MarshalAs(UnmanagedType.U1)]
    static extern bool IsPwrSuspendAllowed();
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
        [PreserveSig] int EnumAudioEndpoints(int flow, uint mask, out IDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice
    {
        [PreserveSig] int Activate(ref Guid id, uint context, IntPtr args, [MarshalAs(UnmanagedType.IUnknown)] out object endpoint);
        [PreserveSig] int OpenPropertyStore(uint access, out IPropertyStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropertyValue value);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PropertyKey
    {
        internal Guid Format;
        internal uint Id;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    struct PropertyValue
    {
        [FieldOffset(0)] internal ushort Type;
        [FieldOffset(8)] internal IntPtr Pointer;
    }

    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropertyValue value);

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
