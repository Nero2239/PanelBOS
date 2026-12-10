using System.Diagnostics;
using System.Media;
using System.Runtime.InteropServices;

namespace PhoneBox;

record DiscordState(string Status);

sealed class DiscordControls : IDisposable
{
    static readonly string[] Clients = ["Discord", "DiscordPTB", "DiscordCanary"];
    SoundPlayer? sound;
    public const string ApprovalRequired = "Requiere una integración de voz aprobada por Discord.";
    public const string LocalAudio = "Solo en la PC";

    public DiscordState Read() => new(IsRunning() ? "unknown" : "closed");

    public string Perform(PanelButton button)
    {
        switch (button.Action)
        {
            case "discord-mute":
            case "discord-deafen":
                if (!TryShortcut(button.Target, out var keys) || !SendToDiscord(keys))
                    throw new IOException("Abre Discord y activa su ventana para poder enviar el atajo.");
                return "Atajo enviado";
            case "discord-open":
                if (button.Target == "voice" && SendToDiscord([(ushort)Keys.ControlKey, (ushort)Keys.Menu, (ushort)Keys.A]))
                    return "Atajo enviado · abrir canal de voz";
                OpenDiscord();
                return "Discord abierto · selecciona la llamada en Windows.";
            case "discord-camera":
                OpenDiscord();
                return "Activa o desactiva la cámara en los controles de Discord en Windows.";
            case "discord-sound":
                if (!IsSoundPath(button.Target) || !File.Exists(button.Target))
                    throw new IOException("El archivo WAV configurado ya no está disponible.");
                using (var stream = File.OpenRead(button.Target))
                {
                    if (stream.Length > 20_000_000)
                        throw new IOException("Selecciona un WAV local de hasta 20 MB.");
                }
                var next = new SoundPlayer(button.Target) { LoadTimeout = 1500 };
                try
                {
                    next.Load();
                    sound?.Stop();
                    sound?.Dispose();
                    sound = next;
                    next.Play();
                }
                catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or IOException)
                {
                    if (sound == next) sound = null;
                    next.Dispose();
                    throw new IOException("Windows no pudo reproducir este archivo WAV.", ex);
                }
                return "Sonido enviado a la salida de la PC.";
            default:
                throw new IOException(ApprovalRequired);
        }
    }

    public static bool IsSoundPath(string path) => Path.IsPathFullyQualified(path) &&
        path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] is '\\' or '/' &&
        path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase);

    public static bool TryShortcut(string input, out ushort[] keys)
    {
        keys = [];
        var parts = input.Split('+', StringSplitOptions.TrimEntries);
        if (parts.Length is < 2 or > 4) return false;
        foreach (var part in parts[..^1])
        {
            var modifier = part.ToUpperInvariant() switch
            {
                "CTRL" => Keys.ControlKey, "SHIFT" => Keys.ShiftKey, "ALT" => Keys.Menu, _ => Keys.None
            };
            if (modifier == Keys.None || keys.Contains((ushort)modifier)) return false;
            keys = [..keys, (ushort)modifier];
        }
        var key = parts[^1].ToUpperInvariant();
        if (key.Length == 1 && char.IsAsciiLetterOrDigit(key[0]))
            keys = [..keys, key[0]];
        else if (key.StartsWith('F') && int.TryParse(key.AsSpan(1), out var index) && index is >= 1 and <= 12)
            keys = [..keys, (ushort)((int)Keys.F1 + index - 1)];
        else return false;
        return true;
    }

    static bool IsRunning() => VisitClients(_ => true);

    static bool VisitClients(Func<Process, bool> visit)
    {
        var session = Process.GetCurrentProcess().SessionId;
        foreach (var name in Clients)
        {
            var processes = Process.GetProcessesByName(name);
            try
            {
                foreach (var process in processes)
                {
                    try { if (process.SessionId == session && visit(process)) return true; }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                }
            }
            finally { foreach (var process in processes) process.Dispose(); }
        }
        return false;
    }

    static IntPtr FocusDiscord()
    {
        IntPtr result = default;
        VisitClients(process =>
        {
            var window = process.MainWindowHandle;
            if (window == IntPtr.Zero) return false;
            if (IsIconic(window)) ShowWindow(window, 9);
            if (GetForegroundWindow() != window) SetForegroundWindow(window);
            if (GetForegroundWindow() != window) return false;
            result = window;
            return true;
        });
        return result;
    }

    static void OpenDiscord()
    {
        if (FocusDiscord() != IntPtr.Zero) return;
        using var process = Process.Start(new ProcessStartInfo("discord://-/channels/@me") { UseShellExecute = true });
    }

    static bool SendToDiscord(ushort[] keys)
    {
        var window = FocusDiscord();
        if (window == IntPtr.Zero || GetForegroundWindow() != window) return false;
        // Evita liberar modificadores que la persona ya está manteniendo pulsados.
        if (keys.Any(key => (GetAsyncKeyState(key) & 0x8000) != 0)) return false;
        var inputs = keys.Select(key => Input.Key(key, false))
            .Concat(keys.Reverse().Select(key => Input.Key(key, true))).ToArray();
        var sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
        if (sent > 0 && sent < inputs.Length)
        {
            var releases = keys.Reverse().Select(key => Input.Key(key, true)).ToArray();
            SendInput((uint)releases.Length, releases, Marshal.SizeOf<Input>());
        }
        return sent == inputs.Length;
    }

    public void Dispose() => sound?.Dispose();

    [StructLayout(LayoutKind.Sequential)]
    struct Input
    {
        public uint Type;
        public InputData Data;
        public static Input Key(ushort key, bool up) => new()
        {
            Type = 1,
            Data = new() { Keyboard = new() { Key = key, Flags = up ? 2u : 0u } }
        };
    }
    [StructLayout(LayoutKind.Explicit)]
    struct InputData
    {
        [FieldOffset(0)] public KeyboardInput Keyboard;
        [FieldOffset(0)] public MouseInput Mouse;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct KeyboardInput { public ushort Key, Scan; public uint Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)]
    struct MouseInput { public int X, Y; public uint MouseData, Flags, Time; public IntPtr Extra; }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll", SetLastError = true)]
    static extern uint SendInput(uint count, Input[] input, int size);
}
