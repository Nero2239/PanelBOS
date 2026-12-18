using System.Diagnostics;
using Windows.Media.Control;
using Windows.Storage.Streams;
using MediaManager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using MediaSession = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Playback = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace PhoneBox;

record SpotifyState(string Status, string? Title = null, string? Artist = null, int? Position = null,
    int? Duration = null, bool CanToggle = false, bool CanPrevious = false, bool CanNext = false, string? CoverId = null,
    bool CanSeek = false, bool? Shuffle = null, string? Repeat = null, int? Volume = null);
record SpotifyCover(string Id, string Data);

sealed class SpotifyControls
{
    static readonly HashSet<string> AppIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "Spotify.exe", "Spotify", "com.squirrel.Spotify.Spotify", "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify"
    };

    readonly SpotifyMixer mixer = new();
    MediaManager? manager;
    string? track;
    string? coverId;
    SpotifyCover? cover;
    public static SpotifyState Unavailable { get; } = new("unavailable");

    public SpotifyCover? Cover(string id) => Volatile.Read(ref cover) is { } found && found.Id == id ? found : null;

    public async Task<SpotifyState> Read()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromMilliseconds(850));
        try
        {
            var session = await Find(deadline.Token);
            if (session is null)
            {
                ChangeTrack(null, null);
                return new(IsRunning() ? "no-track" : "closed");
            }
            var playback = session.GetPlaybackInfo();
            var properties = await session.TryGetMediaPropertiesAsync().AsTask(deadline.Token);
            if (string.IsNullOrWhiteSpace(properties?.Title))
            {
                ChangeTrack(null, null);
                return new("no-track");
            }
            var title = Limit(properties.Title);
            var artist = Limit(properties.Artist);
            ChangeTrack(title + "\0" + artist + "\0" + properties.AlbumTitle, properties.Thumbnail);
            var timeline = session.GetTimelineProperties();
            var duration = (timeline.EndTime - timeline.StartTime).TotalSeconds;
            var current = (timeline.Position - timeline.StartTime).TotalSeconds;
            if (playback.PlaybackStatus == Playback.Playing && timeline.LastUpdatedTime != default)
            {
                var delta = (DateTimeOffset.UtcNow - timeline.LastUpdatedTime).TotalSeconds;
                if (delta is >= 0 and <= 60) current += delta * (playback.PlaybackRate ?? 1);
            }
            var controls = playback.Controls;
            return new(playback.PlaybackStatus switch
            {
                Playback.Playing => "playing",
                Playback.Paused => "paused",
                _ => "no-track"
            }, title, artist, duration > 0 ? (int)Math.Clamp(current, 0, duration) : null,
                duration > 0 ? (int)duration : null, CanToggle(playback),
                controls.IsPreviousEnabled, controls.IsNextEnabled, coverId, controls.IsPlaybackPositionEnabled && duration > 0,
                controls.IsShuffleEnabled ? playback.IsShuffleActive : null,
                controls.IsRepeatEnabled ? playback.AutoRepeatMode?.ToString().ToLowerInvariant() : null,
                mixer.Read());
        }
        catch (Exception ex) when (MediaFailure(ex))
        {
            manager = null;
            return Unavailable;
        }
    }

    public async Task<string> Perform(string action, int? value)
    {
        if (action == "spotify-volume")
        {
            mixer.Set(value!.Value);
            return "Volumen de Spotify actualizado.";
        }

        if (action == "spotify-open")
        {
            using var process = Process.Start(new ProcessStartInfo("spotify:") { UseShellExecute = true });
            return "Solicitud de apertura de Spotify enviada.";
        }

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            var session = await Find(deadline.Token);
            if (session is null) throw new IOException("Reproduce una pista en Spotify para habilitar sus controles.");
            var info = session.GetPlaybackInfo();
            var controls = info.Controls;
            // Spotify interpreta Anterior como reiniciar si la pista ya avanzó.
            // Posicionar al inicio y enviar un solo salto evita saltarse dos pistas.
            if (action == "spotify-previous" && controls.IsPreviousEnabled &&
                controls.IsPlaybackPositionEnabled && Seek(session, 0) is { } rewind &&
                await rewind.AsTask(deadline.Token))
            {
                await Task.Delay(300, deadline.Token);
            }
            var operation = action switch
            {
                "spotify-toggle" when info.PlaybackStatus == Playback.Playing && controls.IsPauseEnabled => session.TryPauseAsync(),
                "spotify-toggle" when info.PlaybackStatus != Playback.Playing && controls.IsPlayEnabled => session.TryPlayAsync(),
                "spotify-toggle" when controls.IsPlayPauseToggleEnabled => session.TryTogglePlayPauseAsync(),
                "spotify-previous" when controls.IsPreviousEnabled => session.TrySkipPreviousAsync(),
                "spotify-next" when controls.IsNextEnabled => session.TrySkipNextAsync(),
                "spotify-seek" when controls.IsPlaybackPositionEnabled && value is >= 0 =>
                    Seek(session, value.Value),
                "spotify-shuffle" when controls.IsShuffleEnabled && info.IsShuffleActive is { } shuffle =>
                    session.TryChangeShuffleActiveAsync(!shuffle),
                "spotify-repeat" when controls.IsRepeatEnabled && info.AutoRepeatMode is { } repeat =>
                    session.TryChangeAutoRepeatModeAsync(repeat switch
                    {
                        Windows.Media.MediaPlaybackAutoRepeatMode.None => Windows.Media.MediaPlaybackAutoRepeatMode.List,
                        Windows.Media.MediaPlaybackAutoRepeatMode.List => Windows.Media.MediaPlaybackAutoRepeatMode.Track,
                        _ => Windows.Media.MediaPlaybackAutoRepeatMode.None
                    }),
                _ => null
            };
            if (operation is null || !await operation.AsTask(deadline.Token))
                throw new IOException("La sesión actual de Spotify no aceptó este control.");
            return "Solicitud aceptada por Spotify.";
        }
        catch (Exception ex) when (MediaFailure(ex))
        {
            manager = null;
            throw new IOException("Windows perdió la sesión de Spotify. Revisa la pista actual.", ex);
        }
    }

    static Windows.Foundation.IAsyncOperation<bool>? Seek(MediaSession session, int seconds)
    {
        var timeline = session.GetTimelineProperties();
        var position = timeline.StartTime + TimeSpan.FromSeconds(seconds);
        var boundsKnown = timeline.MaxSeekTime > timeline.MinSeekTime;
        return position <= timeline.EndTime && (!boundsKnown ||
            position >= timeline.MinSeekTime && position <= timeline.MaxSeekTime)
            ? session.TryChangePlaybackPositionAsync(position.Ticks) : null;
    }

    async Task<MediaSession?> Find(CancellationToken ct)
    {
        manager ??= await MediaManager.RequestAsync().AsTask(ct);
        return manager.GetSessions().FirstOrDefault(session => AppIds.Contains(session.SourceAppUserModelId));
    }

    static bool CanToggle(GlobalSystemMediaTransportControlsSessionPlaybackInfo playback) =>
        playback.Controls.IsPlayPauseToggleEnabled ||
        (playback.PlaybackStatus == Playback.Playing ? playback.Controls.IsPauseEnabled : playback.Controls.IsPlayEnabled);

    void ChangeTrack(string? name, IRandomAccessStreamReference? thumbnail)
    {
        if (track == name && (thumbnail is null || coverId is not null)) return;
        track = name;
        var id = thumbnail is null ? null : Guid.NewGuid().ToString("N");
        Volatile.Write(ref coverId, id);
        Volatile.Write(ref cover, null);
        if (thumbnail is not null && id is not null) _ = ReadCover(thumbnail, id);
    }

    async Task ReadCover(IRandomAccessStreamReference reference, string id)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            using var stream = await reference.OpenReadAsync().AsTask(deadline.Token);
            var length = stream.Size;
            if (length is < 12 or > 2_000_000) return;
            using var reader = new DataReader(stream);
            var loaded = await reader.LoadAsync((uint)length).AsTask(deadline.Token);
            if (loaded != length) return;
            var data = new byte[loaded];
            reader.ReadBytes(data);
            var type = ImageType(data);
            if (type is null) return;
            if (data.Length > 88_000)
            {
                using var original = new MemoryStream(data, writable: false);
                using var image = Image.FromStream(original, useEmbeddedColorManagement: false, validateImageData: true);
                var scale = 128.0 / Math.Max(image.Width, image.Height);
                using var resized = new Bitmap(image, Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale)));
                using var jpeg = new MemoryStream();
                resized.Save(jpeg, System.Drawing.Imaging.ImageFormat.Jpeg);
                data = jpeg.ToArray();
                type = "image/jpeg";
            }
            if (Volatile.Read(ref coverId) == id)
                Volatile.Write(ref cover, new(id, $"data:{type};base64,{Convert.ToBase64String(data)}"));
        }
        catch (Exception ex) when (MediaFailure(ex) || ex is IOException or ArgumentException or System.Runtime.InteropServices.ExternalException) { }
    }

    static string? ImageType(ReadOnlySpan<byte> data)
    {
        if (data[0] == 0xff && data[1] == 0xd8 && data[2] == 0xff) return "image/jpeg";
        if (data[0] == 0x89 && data[1..4].SequenceEqual("PNG"u8)) return "image/png";
        if (data[..4].SequenceEqual("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8)) return "image/webp";
        return null;
    }

    static bool IsRunning()
    {
        var processes = Process.GetProcessesByName("Spotify");
        try { return processes.Length > 0; }
        finally { foreach (var process in processes) process.Dispose(); }
    }

    static bool MediaFailure(Exception ex) => ex is System.Runtime.InteropServices.COMException or
        OperationCanceledException or InvalidOperationException or UnauthorizedAccessException;

    static string Limit(string? value) => value is null ? "" : value[..Math.Min(value.Length, 160)];
}
