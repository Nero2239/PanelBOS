using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PhoneBox;

sealed class SpotifyMixer
{
    public int? Read()
    {
        try { return Visit(null); }
        catch (COMException) { return null; }
    }

    public void Set(int volume)
    {
        if (Visit(volume) is null) throw new IOException("El mezclador de Windows no tiene una sesión de audio de Spotify.");
    }

    static int? Visit(int? level) => WindowsSystem.UseEndpoint<IAudioSessionManager, int?>(0, manager =>
    {
        Marshal.ThrowExceptionForHR(manager.GetSessionEnumerator(out var sessions));
        try
        {
            Marshal.ThrowExceptionForHR(sessions.GetCount(out var count));
            int? current = null;
            for (var index = 0; index < count; index++)
            {
                if (sessions.GetSession(index, out var control) < 0) continue;
                try
                {
                    if (control is not IAudioSessionControl session ||
                        session.GetState(out var state) < 0 || state == 2 ||
                        session.GetProcessId(out var pid) != 0 || !IsSpotify(pid) ||
                        control is not ISimpleAudioVolume volume) continue;

                    var context = Guid.Empty;
                    if (level is { } percent) Marshal.ThrowExceptionForHR(volume.SetMasterVolume(percent / 100f, ref context));
                    if (current is null || state == 1)
                    {
                        Marshal.ThrowExceptionForHR(volume.GetMasterVolume(out var value));
                        current = WindowsSystem.Percent(value * 100);
                        if (level is null && state == 1) return current;
                    }
                }
                finally { Marshal.ReleaseComObject(control); }
            }
            return current;
        }
        finally { Marshal.ReleaseComObject(sessions); }
    });

    static bool IsSpotify(uint pid)
    {
        try
        {
            using var process = Process.GetProcessById((int)pid);
            return process.ProcessName.Equals("Spotify", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager
    {
        [PreserveSig] int GetAudioSessionControl(ref Guid session, uint flags, out IntPtr control);
        [PreserveSig] int GetSimpleAudioVolume(ref Guid session, uint flags, out IntPtr volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator enumerator);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName(out IntPtr name);
        [PreserveSig] int SetDisplayName(IntPtr name, ref Guid context);
        [PreserveSig] int GetIconPath(out IntPtr path);
        [PreserveSig] int SetIconPath(IntPtr path, ref Guid context);
        [PreserveSig] int GetGroupingParam(out Guid group);
        [PreserveSig] int SetGroupingParam(ref Guid group, ref Guid context);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr notify);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr notify);
        [PreserveSig] int GetSessionIdentifier(out IntPtr id);
        [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr id);
        [PreserveSig] int GetProcessId(out uint pid);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, ref Guid context);
        [PreserveSig] int GetMasterVolume(out float level);
    }
}
