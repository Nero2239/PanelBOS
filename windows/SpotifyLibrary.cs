using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Caching.Memory;

namespace PhoneBox;

sealed record SpotifyLink(string ClientId, string DeviceName, string ProtectedRefreshToken = "", bool HistoryAllowed = false);
sealed record SpotifyLibraryEntry(string Id, string Name, string Detail, string? Art, string Kind, int? Position = null,
    DateTimeOffset? AddedAt = null);
sealed record SpotifyPlaylistPage(SpotifyLibraryEntry[] Items, int? NextOffset);
sealed record SpotifySelection(string Kind, string Id, string? PlaylistId = null, int? Position = null, string[]? TrackIds = null);

sealed class SpotifyLibrary(LocalStore store, IDataProtectionProvider keys, string redirectUri) : IDisposable
{
    sealed record Attempt(string State, string Verifier, DateTimeOffset Expires);
    sealed record Access(string Token, DateTimeOffset Expires);

    const string SettingsFile = "spotify-link.json";
    const string HistoryScope = "user-read-recently-played";
    const string Scopes = "playlist-read-private playlist-read-collaborative user-read-playback-state user-modify-playback-state " + HistoryScope;
    public const string DjId = "37i9dQZF1EYkqdzj48dyYq";
    readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(8)
    };
    readonly SemaphoreSlim gate = new(1, 1);
    readonly MemoryCache covers = new(new MemoryCacheOptions { SizeLimit = 1024 });
    readonly IDataProtector protector = keys.CreateProtector("PhoneBox.Spotify.RefreshToken.v1");
    volatile SpotifyLink settings = store.Read(SettingsFile, new SpotifyLink("", Environment.MachineName));
    Access? access;
    Attempt? attempt;

    public string RedirectUri => redirectUri;
    public string ClientId => settings.ClientId;
    public string DeviceName => settings.DeviceName;
    public bool Linked => settings.ProtectedRefreshToken.Length > 0;
    public bool HistoryAllowed => settings.HistoryAllowed;

    public async Task Begin(string clientId, string deviceName)
    {
        clientId = clientId.Trim();
        deviceName = deviceName.Trim();
        if (!ValidId(clientId, 32) || deviceName.Length is < 1 or > 120)
            throw new ArgumentException("Introduce el Client ID de Spotify y el nombre de la PC en el selector de dispositivos de Spotify.");

        await gate.WaitAsync();
        try
        {
            var current = settings;
            if (current.ClientId != clientId) access = null;
            Save(current.ClientId == clientId ? current with { DeviceName = deviceName } : new(clientId, deviceName));
            var verifier = RandomKey();
            var next = new Attempt(RandomKey(), verifier, DateTimeOffset.UtcNow.AddMinutes(5));
            attempt = next;
            var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
            var query = Query(("client_id", clientId), ("response_type", "code"), ("redirect_uri", RedirectUri),
                ("scope", Scopes), ("state", next.State), ("code_challenge_method", "S256"), ("code_challenge", challenge));
            using var browser = Process.Start(new ProcessStartInfo("https://accounts.spotify.com/authorize?" + query)
                { UseShellExecute = true });
        }
        finally { gate.Release(); }
    }

    public async Task Complete(string? state, string? code, CancellationToken stop)
    {
        await gate.WaitAsync(stop);
        try
        {
            if (attempt is not { } pending || state != pending.State || pending.Expires < DateTimeOffset.UtcNow)
                throw new ArgumentException("La solicitud de vínculo venció o no coincide. Vuelve a iniciar desde el editor.");
            attempt = null;
            if (string.IsNullOrWhiteSpace(code))
                throw new ArgumentException("Spotify no autorizó el vínculo.");
            using var result = await Exchange(stop, ("grant_type", "authorization_code"), ("code", code),
                ("code_verifier", pending.Verifier), ("redirect_uri", RedirectUri));
            UpdateToken(result.RootElement, allowExistingRefresh: false);
        }
        finally { gate.Release(); }
    }

    public async Task Unlink()
    {
        await gate.WaitAsync();
        try
        {
            Save(settings with { ProtectedRefreshToken = "", HistoryAllowed = false });
            attempt = null;
            access = null;
        }
        finally { gate.Release(); }
    }

    public async Task<SpotifyLibraryEntry[]> Search(string? query, CancellationToken stop)
    {
        query = query?.Trim();
        if (string.IsNullOrEmpty(query) || query.Length > 120)
            throw new ArgumentException("Escribe un título o artista de 1 a 120 caracteres.");
        using var result = await Get("search?" + Query(("q", query), ("type", "track,album,playlist"), ("limit", "10")), stop);
        return new[] { "track", "album", "playlist" }
            .SelectMany(kind => result.RootElement.TryGetProperty(kind + "s", out var entries)
                ? ReadEntries(entries.GetProperty("items"), kind) : []).ToArray();
    }

    public async Task<SpotifyPlaylistPage> Playlists(int offset, CancellationToken stop)
    {
        using var result = await Get(PagePath("me/playlists", offset), stop);
        var page = result.RootElement;
        return new(ReadEntries(page.GetProperty("items"), "playlist"), NextOffset(page, offset));
    }

    public async Task<SpotifyPlaylistPage> PlaylistTracks(string? id, int offset, CancellationToken stop)
    {
        if (!ValidId(id, 22)) throw new ArgumentException("Selecciona una playlist válida.");
        try
        {
            using var result = await Get(PagePath($"playlists/{id}/items", offset), stop);
            var page = result.RootElement;
            var entries = page.GetProperty("items").EnumerateArray().Select((row, index) =>
            {
                // Spotify devuelve «item» en la API actual y «track» en algunas respuestas anteriores.
                if (row.ValueKind != JsonValueKind.Object) return null;
                if (!row.TryGetProperty("item", out var track) && !row.TryGetProperty("track", out track)) return null;
                var song = Entry(track, "track", offset + index);
                return song is not null && row.TryGetProperty("added_at", out var added) &&
                    added.ValueKind == JsonValueKind.String && added.TryGetDateTimeOffset(out var date)
                    ? song with { AddedAt = date } : song;
            }).OfType<SpotifyLibraryEntry>().ToArray();
            return new(entries, NextOffset(page, offset));
        }
        catch (SpotifyApiException ex) when (ex.Status is HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
        {
            throw new IOException("Spotify no permite consultar las canciones de esta playlist. Ábrela en Spotify para verlas.");
        }
    }

    public async Task<SpotifyLibraryEntry[]> Recent(CancellationToken stop)
    {
        if (!HistoryAllowed) throw new IOException("Vuelve a vincular Spotify en Windows y acepta el permiso de historial.");
        using var result = await Get("me/player/recently-played?limit=50", stop);
        var recent = new List<SpotifyLibraryEntry>();
        var repeats = new List<SpotifyLibraryEntry>();
        var seen = new HashSet<(string Kind, string Id)>();
        void Add(SpotifyLibraryEntry? entry)
        {
            if (entry is not null && seen.Add((entry.Kind, entry.Id))) recent.Add(entry);
        }

        foreach (var play in result.RootElement.GetProperty("items").EnumerateArray())
        {
            if (!play.TryGetProperty("track", out var track) || track.ValueKind != JsonValueKind.Object) continue;
            if (Entry(track, "track") is { } song)
            {
                if (seen.Add((song.Kind, song.Id))) recent.Add(song);
                else repeats.Add(song);
            }
            if (!play.TryGetProperty("context", out var context)) continue;
            var uri = ReadText(context, "uri").Split(':');
            if (uri.Length != 3 || uri[0] != "spotify" || !ValidId(uri[2], 22)) continue;
            if (uri[1] == "album" && track.TryGetProperty("album", out var album) && ReadText(album, "id") == uri[2])
                Add(Entry(album, "album"));
        }

        if (recent.Count < 10) recent.AddRange(repeats.Take(10 - recent.Count));
        return recent.Take(24).ToArray();
    }

    const int PageSize = 20;

    static string PagePath(string path, int offset)
    {
        if (offset is < 0 or > 100_000) throw new ArgumentException("Página de Spotify inválida.");
        return $"{path}?limit={PageSize}&offset={offset}";
    }

    static int? NextOffset(JsonElement page, int offset) => ReadText(page, "next").Length > 0 ? offset + PageSize : null;

    public async Task<string?> Art(string id, CancellationToken stop)
    {
        const int limit = 131_072;
        if (id.Length != 64 || !id.All(char.IsAsciiHexDigit) || !covers.TryGetValue<Uri>(id, out var url) || url is null) return null;
        using var response = await client.GetAsync(url,
            HttpCompletionOption.ResponseHeadersRead, stop);
        var mime = response.Content.Headers.ContentType?.MediaType;
        if (!response.IsSuccessStatusCode || mime is not ("image/jpeg" or "image/png" or "image/webp") ||
            response.Content.Headers.ContentLength > limit) return null;
        await using var input = await response.Content.ReadAsStreamAsync(stop);
        using var output = new MemoryStream();
        var buffer = new byte[4096];
        int read;
        while ((read = await input.ReadAsync(buffer, stop)) > 0)
        {
            if (output.Length + read > limit) return null;
            output.Write(buffer, 0, read);
        }
        return $"data:{mime};base64,{Convert.ToBase64String(output.ToArray())}";
    }

    public async Task Play(SpotifySelection selection, CancellationToken stop)
    {
        var uri = ContentUri(selection);
        object payload = selection.Kind == "track" ? new { uris = new[] { uri } } : new { context_uri = uri };
        if (selection.TrackIds is { } tracks)
        {
            if (selection.Kind != "track" || selection.PlaylistId != null || tracks.Length > 10000 ||
                selection.Position is not int index || index < 0 || index >= tracks.Length ||
                tracks[index] != selection.Id || tracks.Any(id => !ValidId(id, 22)))
                throw new ArgumentException("La cola de Spotify no coincide con la canción seleccionada.");
            payload = new { uris = tracks.Select(id => "spotify:track:" + id).ToArray(), offset = new { position = index } };
        }
        else if (selection.PlaylistId is not null)
        {
            if (selection.Kind != "track" || !ValidId(selection.PlaylistId, 22) || selection.Position is not (>= 0 and <= 100_000))
                throw new ArgumentException("Selecciona una canción válida de la playlist.");
            payload = new { context_uri = "spotify:playlist:" + selection.PlaylistId, offset = new { position = selection.Position } };
        }
        var destination = settings.DeviceName;
        using var result = await Get("me/player/devices", stop);
        var devices = result.RootElement.GetProperty("devices").EnumerateArray()
            .Where(item => string.Equals(ReadText(item, "type"), "Computer", StringComparison.OrdinalIgnoreCase)
                && string.Equals(ReadText(item, "name"), destination, StringComparison.OrdinalIgnoreCase)
                && item.TryGetProperty("is_restricted", out var restricted) && restricted.ValueKind == JsonValueKind.False
                && ReadText(item, "id").Length > 0).ToArray();
        if (devices.Length != 1)
            throw new IOException($"Spotify no encontró un dispositivo de PC único llamado «{destination}». Abre Spotify en Windows y revisa el nombre en el editor.");
        using var response = await Send(HttpMethod.Put, "me/player/play?" + Query(("device_id", ReadText(devices[0], "id"))), payload, stop);
    }

    public void Open(SpotifySelection selection)
    {
        var uri = selection.Kind == "dj" ? "spotify:playlist:" + DjId : ContentUri(selection);
        try { using var launch = Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { throw new IOException("Windows no pudo abrir Spotify. Comprueba que la aplicación de escritorio esté instalada."); }
    }

    static string ContentUri(SpotifySelection selection)
    {
        if (selection.Kind is not ("track" or "album" or "playlist") || !ValidId(selection.Id, 22))
            throw new ArgumentException("Selecciona contenido válido de Spotify.");
        return $"spotify:{selection.Kind}:{selection.Id}";
    }

    async Task<JsonDocument> Get(string path, CancellationToken stop)
    {
        using var response = await Send(HttpMethod.Get, path, null, stop);
        return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(stop), cancellationToken: stop);
    }

    async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body, CancellationToken stop)
    {
        var token = await GetAccess(stop);
        using var request = new HttpRequestMessage(method, "https://api.spotify.com/v1/" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        if (body is not null) request.Content = JsonContent.Create(body);
        var response = await client.SendAsync(request, stop);
        if (response.IsSuccessStatusCode) return response;
        var status = response.StatusCode;
        response.Dispose();
        if (status == HttpStatusCode.Unauthorized) Interlocked.CompareExchange(ref access, null, token);
        throw new SpotifyApiException(status, status switch
        {
            HttpStatusCode.Unauthorized => "Spotify rechazó el vínculo. Vuelve a vincular la cuenta si el error persiste.",
            HttpStatusCode.Forbidden => "Spotify rechazó la acción. Comprueba los permisos de la cuenta y que tenga Premium para iniciar la reproducción.",
            HttpStatusCode.NotFound => "Spotify no tiene disponible esa canción, playlist o dispositivo.",
            HttpStatusCode.TooManyRequests => "Spotify recibió demasiadas solicitudes. Espera un momento y vuelve a probar.",
            _ => "Spotify no pudo completar la solicitud."
        });
    }

    async Task<Access> GetAccess(CancellationToken stop)
    {
        await gate.WaitAsync(stop);
        try
        {
            if (access is { } current && current.Expires > DateTimeOffset.UtcNow) return current;
            if (!Linked) throw new IOException("Vincula Spotify en el editor de Windows.");
            string refresh;
            try { refresh = protector.Unprotect(settings.ProtectedRefreshToken); }
            catch (CryptographicException) { throw new IOException("Vuelve a vincular Spotify en esta cuenta de Windows."); }
            using var result = await Exchange(stop, ("grant_type", "refresh_token"), ("refresh_token", refresh));
            return UpdateToken(result.RootElement, allowExistingRefresh: true);
        }
        finally { gate.Release(); }
    }

    async Task<JsonDocument> Exchange(CancellationToken stop, params (string Key, string Value)[] fields)
    {
        using var body = new FormUrlEncodedContent(fields.Append((Key: "client_id", Value: settings.ClientId))
            .Select(item => KeyValuePair.Create(item.Key, item.Value)));
        using var response = await client.PostAsync("https://accounts.spotify.com/api/token", body, stop);
        if (!response.IsSuccessStatusCode)
            throw new IOException("Spotify no aceptó la autorización. Comprueba el Client ID, el URI de redirección y la cuenta permitida.");
        return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(stop), cancellationToken: stop);
    }

    Access UpdateToken(JsonElement result, bool allowExistingRefresh)
    {
        var token = ReadText(result, "access_token");
        var refresh = ReadText(result, "refresh_token");
        if (token.Length == 0 || (refresh.Length == 0 && !allowExistingRefresh))
            throw new IOException("Spotify devolvió una autorización incompleta.");
        if (refresh.Length > 0 || result.TryGetProperty("scope", out _) || !allowExistingRefresh)
        {
            var scope = ReadText(result, "scope");
            var history = scope.Length > 0 ? scope.Split(' ').Contains(HistoryScope)
                : !allowExistingRefresh || settings.HistoryAllowed;
            Save(settings with
            {
                ProtectedRefreshToken = refresh.Length > 0 ? protector.Protect(refresh) : settings.ProtectedRefreshToken,
                HistoryAllowed = history
            });
        }
        var seconds = result.TryGetProperty("expires_in", out var expiry) && expiry.TryGetInt32(out var value) ? value : 3600;
        return access = new(token, DateTimeOffset.UtcNow.AddSeconds(Math.Max(0, seconds - 30)));
    }

    void Save(SpotifyLink next)
    {
        store.Write(SettingsFile, next);
        settings = next;
    }

    string? ArtId(JsonElement item)
    {
        if (!item.TryGetProperty("images", out var images) || images.ValueKind != JsonValueKind.Array) return null;
        foreach (var image in images.EnumerateArray().Reverse())
        {
            if (!Uri.TryCreate(ReadText(image, "url"), UriKind.Absolute, out var uri) ||
                uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo.Length != 0 ||
                uri.IdnHost is not ("i.scdn.co" or "mosaic.scdn.co" or "image-cdn-ak.spotifycdn.com" or "image-cdn-fa.spotifycdn.com" or "playlist-cover.scdn.co")) continue;
            var id = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(uri.AbsoluteUri)));
            covers.Set(id, uri, new MemoryCacheEntryOptions().SetSize(1).SetSlidingExpiration(TimeSpan.FromMinutes(30)));
            return id;
        }
        return null;
    }

    SpotifyLibraryEntry[] ReadEntries(JsonElement items, string kind) =>
        items.EnumerateArray().Select(item => Entry(item, kind)).OfType<SpotifyLibraryEntry>().ToArray();

    SpotifyLibraryEntry? Entry(JsonElement item, string kind, int? position = null)
    {
        var id = ReadText(item, "id");
        if (!ValidId(id, 22) || (position is not null && ReadText(item, "type") is not ("" or "track"))) return null;
        var detail = item.TryGetProperty("artists", out var artists) && artists.ValueKind == JsonValueKind.Array
            ? string.Join(", ", artists.EnumerateArray().Select(artist => ReadText(artist, "name")))
            : item.TryGetProperty("owner", out var owner) ? ReadText(owner, "display_name") : "";
        var art = kind == "track" && item.TryGetProperty("album", out var album) ? ArtId(album) : ArtId(item);
        return new(id, ReadText(item, "name"), detail, art, kind, position);
    }

    sealed class SpotifyApiException(HttpStatusCode status, string message) : IOException(message)
    {
        public HttpStatusCode Status { get; } = status;
    }

    static string ReadText(JsonElement item, string name) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    static bool ValidId(string? value, int length) =>
        value?.Length == length && value.All(char.IsAsciiLetterOrDigit);

    static string Query(params (string Key, string Value)[] fields) => string.Join("&",
        fields.Select(item => item.Key + "=" + Uri.EscapeDataString(item.Value)));

    static string RandomKey() => Base64Url(RandomNumberGenerator.GetBytes(32));
    static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public void Dispose()
    {
        client.Dispose();
        gate.Dispose();
        covers.Dispose();
    }
}
