using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace PhoneBox;

record PanelButton(string Id, string Name, string Icon, string Action, string Target);
record Settings(PanelButton[] Desktop, PanelButton[] Obs, int ObsPort, string ObsPassword)
{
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

    public void Write<T>(string name, T value) => WriteBytes(name, JsonSerializer.SerializeToUtf8Bytes(value, Json));

    void WriteBytes(string name, byte[] bytes)
    {
        var path = Path.Combine(directory, name);
        var temp = path + ".tmp";
        File.WriteAllBytes(temp, bytes);
        File.Move(temp, path, overwrite: true);
    }

    public X509Certificate2 Certificate()
    {
        var path = Path.Combine(directory, "wifi.pfx");
        if (File.Exists(path))
            return X509CertificateLoader.LoadPkcs12FromFile(path, "", X509KeyStorageFlags.UserKeySet);

        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=PhoneBox", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("phonebox");
        request.CertificateExtensions.Add(san.Build());
        using var generated = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(10));
        var bytes = generated.Export(X509ContentType.Pfx, "");
        WriteBytes("wifi.pfx", bytes);
        return X509CertificateLoader.LoadPkcs12(bytes, "", X509KeyStorageFlags.UserKeySet);
    }
}

sealed class Pairing(LocalStore store, string fingerprint)
{
    readonly object gate = new();
    readonly HashSet<string> devices = store.Read("devices.json", new HashSet<string>());
    string code = "";
    DateTimeOffset expires;
    int attempts;

    public object NewCode()
    {
        lock (gate)
        {
            code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
            expires = DateTimeOffset.UtcNow.AddMinutes(5);
            attempts = 0;
            var wireless = fingerprint.Length == 0 ? null : code + "-" + fingerprint;
            return new { usb = code, wifi = wireless, expires };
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
