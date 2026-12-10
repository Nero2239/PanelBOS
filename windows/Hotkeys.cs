using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PhoneBox;

// Envía atajos con SendInput. Nada en esta clase restaura, activa ni cambia ventanas.
static class Hotkeys
{
    static readonly string[] DiscordClients = ["Discord", "DiscordPTB", "DiscordCanary"];
    static readonly (string Name, Keys Key)[] Named =
    [
        ("Space", Keys.Space), ("Tab", Keys.Tab), ("Enter", Keys.Enter), ("Esc", Keys.Escape),
        ("Backspace", Keys.Back), ("Up", Keys.Up), ("Down", Keys.Down), ("Left", Keys.Left),
        ("Right", Keys.Right), ("Home", Keys.Home), ("End", Keys.End), ("PageUp", Keys.PageUp),
        ("PageDown", Keys.PageDown), ("Insert", Keys.Insert), ("Delete", Keys.Delete), ("Pause", Keys.Pause)
    ];

    public static bool TryParse(string input, out ushort[] keys)
    {
        keys = [];
        var parts = input.Split('+', StringSplitOptions.TrimEntries);
        if (parts.Length is < 1 or > 5) return false;
        var result = new List<ushort>();
        foreach (var part in parts[..^1])
        {
            var modifier = part.ToUpperInvariant() switch
            {
                "CTRL" => Keys.ControlKey, "SHIFT" => Keys.ShiftKey, "ALT" => Keys.Menu, "WIN" => Keys.LWin,
                _ => Keys.None
            };
            if (modifier == Keys.None || result.Contains((ushort)modifier)) return false;
            result.Add((ushort)modifier);
        }
        if (KeyCode(parts[^1]) is not { } key) return false;
        // Sin modificadores solo se aceptan teclas de función: una letra suelta escribiría en el juego.
        if (result.Count == 0 && (key < Keys.F1 || key > Keys.F24)) return false;
        result.Add((ushort)key);
        keys = [.. result];
        return true;
    }

    static Keys? KeyCode(string name)
    {
        var upper = name.ToUpperInvariant();
        if (upper.Length == 1 && char.IsAsciiLetterOrDigit(upper[0])) return (Keys)upper[0];
        if (upper.StartsWith('F') && int.TryParse(upper.AsSpan(1), out var f) && f is >= 1 and <= 24)
            return Keys.F1 + (f - 1);
        if (upper.StartsWith("NUM") && int.TryParse(upper.AsSpan(3), out var n) && n is >= 0 and <= 9)
            return Keys.NumPad0 + n;
        // Signos que dependen de la distribución del teclado (por ejemplo, ñ).
        if (upper.StartsWith("VK") && int.TryParse(upper.AsSpan(2), out var raw) && raw is >= 0xBA and <= 0xE2)
            return (Keys)raw;
        foreach (var item in Named)
            if (item.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return item.Key;
        return null;
    }

    static string? KeyName(Keys code)
    {
        if (code >= Keys.A && code <= Keys.Z || code >= Keys.D0 && code <= Keys.D9) return ((char)code).ToString();
        if (code >= Keys.F1 && code <= Keys.F24) return "F" + (code - Keys.F1 + 1);
        if (code >= Keys.NumPad0 && code <= Keys.NumPad9) return "Num" + (code - Keys.NumPad0);
        if ((int)code is >= 0xBA and <= 0xE2) return "VK" + (int)code;
        foreach (var item in Named)
            if (item.Key == code) return item.Name;
        return null;
    }

    // Convierte la tecla capturada en el editor al texto que se guarda.
    public static string? Format(Keys keyData, bool windowsKey)
    {
        if (KeyName(keyData & Keys.KeyCode) is not { } name) return null;
        var parts = new List<string>();
        if ((keyData & Keys.Control) != 0) parts.Add("Ctrl");
        if ((keyData & Keys.Shift) != 0) parts.Add("Shift");
        if ((keyData & Keys.Alt) != 0) parts.Add("Alt");
        if (windowsKey) parts.Add("Win");
        parts.Add(name);
        var text = string.Join("+", parts);
        return TryParse(text, out _) ? text : null;
    }

    public static bool HasShortcut(PanelButton button) =>
        button.Action is "hotkey" or "discord-mute" or "discord-deafen" or "discord-camera" &&
        button.Target.Length > 0 && button.Target != "window";

    // Devuelve el motivo si el atajo exige una aplicación al frente y hay otra.
    public static string? Blocked(PanelButton button, string foreground)
    {
        if (!HasShortcut(button) || button.Mode != "active") return null;
        var discord = button.Action.StartsWith("discord-", StringComparison.Ordinal);
        var app = discord ? "Discord" : AppName(button.App);
        if (app.Length == 0) return null;
        var matches = app.Equals(foreground, StringComparison.OrdinalIgnoreCase) ||
            app.Equals("Discord", StringComparison.OrdinalIgnoreCase) &&
            DiscordClients.Contains(foreground, StringComparer.OrdinalIgnoreCase);
        return matches ? null : $"Solo con {app} al frente";
    }

    public static string AppName(string value)
    {
        var name = value.Trim();
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    public static string ForegroundProcess()
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out var id) == 0) return "";
        try
        {
            using var process = Process.GetProcessById((int)id);
            return process.ProcessName;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return ""; }
    }

    public static void Send(string shortcut)
    {
        if (!TryParse(shortcut, out var keys))
            throw new IOException("El atajo guardado no es válido. Vuelve a capturarlo en Windows.");
        // Evita soltar teclas que la persona mantiene pulsadas mientras juega.
        if (keys.Any(key => (GetAsyncKeyState(key) & 0x8000) != 0))
            throw new IOException("Hay una tecla del atajo pulsada en la PC. Suéltala y vuelve a pulsar.");
        var down = keys.Select(key => Input.Key(key, false)).ToArray();
        var up = keys.Reverse().Select(key => Input.Key(key, true)).ToArray();
        uint sent = 0;
        try
        {
            sent = SendInput((uint)down.Length, down, Marshal.SizeOf<Input>());
            // Una pulsación de duración cero puede pasar inadvertida para algunas aplicaciones.
            Thread.Sleep(30);
        }
        finally { SendInput((uint)up.Length, up, Marshal.SizeOf<Input>()); }
        if (sent != down.Length) throw new IOException("Windows no permitió enviar el atajo.");
    }

    static bool IsExtended(ushort key) => (Keys)key is Keys.Up or Keys.Down or Keys.Left or Keys.Right or
        Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown or Keys.Insert or Keys.Delete or Keys.LWin;

    [StructLayout(LayoutKind.Sequential)]
    struct Input
    {
        public uint Type;
        public InputData Data;
        public static Input Key(ushort key, bool up) => new()
        {
            Type = 1,
            Data = new()
            {
                Keyboard = new()
                {
                    Key = key,
                    Scan = (ushort)MapVirtualKey(key, 0),
                    Flags = (up ? 2u : 0u) | (IsExtended(key) ? 1u : 0u)
                }
            }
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
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);
    [DllImport("user32.dll", SetLastError = true)]
    static extern uint SendInput(uint count, Input[] input, int size);
}
