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
            case "discord-camera":
                // Segundo plano: solo se envían teclas. La ventana de Discord no se toca.
                if (!IsRunning()) throw new IOException("Discord está cerrado.");
                Hotkeys.Send(button.Target);
                return "Atajo enviado · sin confirmar";
            case "discord-open":
                // Único control que trae Discord al frente a propósito.
                if (!FocusDiscord())
                {
                    using var started = Process.Start(new ProcessStartInfo("discord://-/channels/@me") { UseShellExecute = true });
                    return "Discord abierto · selecciona la llamada en Windows.";
                }
                if (button.Target != "voice") return "Discord al frente.";
                Hotkeys.Send("Ctrl+Alt+A");
                return "Atajo enviado · abrir canal de voz";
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

    static bool FocusDiscord() => VisitClients(process =>
    {
        var window = process.MainWindowHandle;
        if (window == IntPtr.Zero) return false;
        if (IsIconic(window)) ShowWindow(window, 9);
        if (GetForegroundWindow() != window) SetForegroundWindow(window);
        return GetForegroundWindow() == window;
    });

    public void Dispose() => sound?.Dispose();

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
}
