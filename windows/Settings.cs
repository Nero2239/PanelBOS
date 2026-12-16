using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhoneBox;

record PanelButton(string Id, string Name, string Icon, string Action, string Target)
{
    // "global" (o vacío) envía el atajo siempre; "active" lo envía a la ventana activa.
    public string Mode { get; init; } = "";
    public bool Hidden { get; init; }
    public bool ManualIcon { get; init; }
    // Aplicación de referencia (nombre del proceso).
    public string App { get; init; } = "";
    [JsonIgnore] public bool IsCustom => Id.StartsWith("custom-", StringComparison.Ordinal);
}
record Settings(PanelButton[] Desktop, PanelButton[] Obs, int ObsPort, string ObsPassword)
{
    // Las referencias guardan solo el identificador. El destino permanece en el perfil original.
    public PanelButton[] QuickAccess { get; init; } =
        new[] { "discord-open", "discord-mute", "record", "spotify-open", "windows-camera", "system-sleep" }
            .Select(Reference).ToArray();

    public static PanelButton Reference(string id) => new(id, "", "", "reference", "");
    public static readonly PanelButton[] Tools =
    [
        new("windows-camera", "Cámara de Windows", "camera", "open", "windows-camera"),
        new("system-sleep", "Suspender PC", "pause", "system-sleep", "")
    ];

    public IEnumerable<PanelButton> Sources() => Desktop.Concat(Obs).Concat(Discord).Concat(Spotify).Concat(Tools);
    public PanelButton[] QuickButtons()
    {
        var sources = Sources().ToDictionary(b => b.Id);
        return QuickAccess.Select(b => b.Action == "reference" ? sources.GetValueOrDefault(b.Id) : b)
            .OfType<PanelButton>().ToArray();
    }

    // La ficha local de Android no es un comando ejecutable por la PC.
    public bool WhatsAppVisible { get; init; } = true;
    public int WhatsAppPosition { get; init; } = 5;
    public PanelButton[] Spotify { get; init; } =
    [
        new("spotify-toggle", "Reproducir / Pausar", "play", "spotify-toggle", ""),
        new("spotify-previous", "Anterior", "back", "spotify-previous", ""),
        new("spotify-next", "Siguiente", "next", "spotify-next", ""),
        new("spotify-open", "Abrir Spotify", "spotify", "spotify-open", ""),
        new("spotify-shuffle", "Aleatorio", "shuffle", "spotify-shuffle", ""),
        new("spotify-repeat", "Repetir", "repeat", "spotify-repeat", "")
    ];
    public PanelButton[] Discord { get; init; } =
    [
        new("discord-mute", "Micrófono", "mic", "discord-mute", "Ctrl+Shift+M"),
        new("discord-deafen", "Audio de llamada", "headphones", "discord-deafen", "Ctrl+Shift+D"),
        new("discord-camera", "Cámara", "camera", "discord-camera", ""),
        new("discord-open", "Abrir Discord", "discord", "discord-open", "voice"),
        new("discord-leave", "Salir", "hangup", "discord-leave", ""),
        new("discord-sound-1", "Sonido 1", "play", "discord-sound", ""),
        new("discord-sound-2", "Sonido 2", "play", "discord-sound", "")
    ];

    public static Settings Default() => new(
    [
        new("down", "Bajar volumen", "minus", "down", ""),
        new("up", "Subir volumen", "plus", "up", ""),
        new("mute", "Silenciar salida", "speaker", "mute", ""),
        new("browser", "Navegador", "globe", "open", "browser"),
        new("files", "Explorador", "folder", "open", "explorer"),
        new("obs", "Abrir OBS", "obs", "open", "obs")
    ],
    [
        new("scene-a", "Escena 1", "layers", "scene", ""),
        new("scene-b", "Escena 2", "layers", "scene", ""),
        new("mic", "Micrófono", "mic", "mic", ""),
        new("record", "Grabación", "record", "record", "")
    ], 4455, "");

    // Adapta perfiles guardados por versiones anteriores sin perder botones ni nombres propios.
    public Settings Migrate() => this with
    {
        Spotify = Spotify.Concat(Default().Spotify.Where(b => (b.Id is "spotify-shuffle" or "spotify-repeat") &&
            !Spotify.Any(existing => existing.Id == b.Id))).ToArray(),
        Discord = Discord.Select(button =>
            button.Action == "discord-camera" && button.Target == "window" ? button with { Target = "" }
            : button.Id == "discord-open" && button.Name == "Abrir llamada" ? button with { Name = "Abrir Discord" }
            : button).ToArray()
    };
}

sealed class LocalStore
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    readonly string directory;
    public LocalStore(string directory)
    {
        this.directory = directory;
        Directory.CreateDirectory(directory);
    }

    public T Read<T>(string name, T fallback)
    {
        var path = Path.Combine(directory, name);
        return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json)
            ?? throw new InvalidDataException($"El archivo {name} está vacío.") : fallback;
    }

    public void Backup(string name, string copy)
    {
        var source = Path.Combine(directory, name);
        var target = Path.Combine(directory, copy);
        if (File.Exists(source) && !File.Exists(target)) File.Copy(source, target);
    }

    public void Write<T>(string name, T value) => WriteBytes(name, JsonSerializer.SerializeToUtf8Bytes(value, Json));

    void WriteBytes(string name, byte[] bytes)
    {
        var path = Path.Combine(directory, name);
        var temp = path + ".tmp";
        File.WriteAllBytes(temp, bytes);
        File.Move(temp, path, overwrite: true);
    }

}

record PairingCode(string Usb, DateTimeOffset Expires);

sealed class Pairing(LocalStore store)
{
    readonly object gate = new();
    readonly HashSet<string> devices = store.Read("devices.json", new HashSet<string>());
    string code = "";
    DateTimeOffset expires;
    int attempts;

    public PairingCode NewCode()
    {
        lock (gate)
        {
            code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
            expires = DateTimeOffset.UtcNow.AddMinutes(5);
            attempts = 0;
            return new(code, expires);
        }
    }

    public string? Pair(string? supplied)
    {
        lock (gate)
        {
            if (supplied?.Length != 6 || DateTimeOffset.UtcNow >= expires || attempts >= 8)
                return null;
            attempts++;
            if (!CryptographicOperations.FixedTimeEquals(
                    System.Text.Encoding.UTF8.GetBytes(supplied), System.Text.Encoding.UTF8.GetBytes(code)))
                return null;
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            devices.Add(Hash(token));
            try { store.Write("devices.json", devices); }
            catch { devices.Remove(Hash(token)); throw; }
            expires = default;
            return token;
        }
    }

    public bool Contains(string token)
    {
        lock (gate) return token.Length == 64 && devices.Contains(Hash(token));
    }

    public void Revoke()
    {
        lock (gate)
        {
            store.Write("devices.json", Array.Empty<string>());
            devices.Clear();
            expires = default;
        }
    }

    static string Hash(string value) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)));
}