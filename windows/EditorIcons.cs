using Microsoft.Win32;
using System.Diagnostics;

namespace PhoneBox;

// Se consulta el shell una vez por destino, nunca desde OnPaint.
sealed class EditorIcons : IDisposable
{
    readonly Dictionary<string, Bitmap?> cache = new(StringComparer.OrdinalIgnoreCase);

    public Bitmap? Get(PanelButton item)
    {
        if (item.Action == "android-whatsapp")
        {
            if (!cache.TryGetValue(item.Id, out var icon))
            {
                using var stream = typeof(EditorIcons).Assembly.GetManifestResourceStream("panel/whatsapp.png")!;
                using var image = new Bitmap(stream);
                icon = cache[item.Id] = new Bitmap(image);
            }
            return icon;
        }
        var key = item.Action switch
        {
            "open" when item.Icon is "bolt" or "globe" or "folder" or "obs" => item.Target,
            "discord-open" when item.Icon == "discord" => "Discord",
            "spotify-open" when item.Icon == "spotify" => "Spotify",
            _ => ""
        };
        if (key == "" || item.ManualIcon) return null;
        if (cache.TryGetValue(key, out var bitmap)) return bitmap;
        try
        {
            var path = key switch
            {
                "browser" => Browser(),
                "explorer" => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                "obs" => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"obs-studio\bin\64bit\obs64.exe"),
                "Discord" or "Spotify" => Installed(key),
                _ => key
            };
            if (path != null && Path.IsPathFullyQualified(path) && !path.StartsWith(@"\\") && File.Exists(path))
            {
                using var icon = Icon.ExtractIcon(path, 0, 64);
                bitmap = icon?.ToBitmap();
            }
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException or
            System.ComponentModel.Win32Exception or InvalidOperationException or System.Runtime.InteropServices.ExternalException or System.Security.SecurityException)
        { }
        return cache[key] = bitmap;
    }

    static string? Browser()
    {
        var id = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice", "ProgId", null);
        var cmd = Registry.GetValue($@"HKEY_CLASSES_ROOT\{id}\shell\open\command", "", null) as string;
        return cmd?.TrimStart('"').Split('"')[0];
    }

    static string? Installed(string name)
    {
        var processes = Process.GetProcessesByName(name);
        try
        {
            foreach (var process in processes)
                if (process.MainModule?.FileName is { } path) return path;
        }
        finally { foreach (var process in processes) process.Dispose(); }
        if (name == "Spotify") return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Spotify\Spotify.exe");
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Discord");
        return Directory.Exists(root) ? Directory.EnumerateDirectories(root, "app-*").OrderDescending()
            .Select(folder => Path.Combine(folder, "Discord.exe")).FirstOrDefault(File.Exists) : null;
    }

    public void Dispose()
    {
        foreach (var bitmap in cache.Values) bitmap?.Dispose();
    }
}