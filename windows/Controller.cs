using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PhoneBox;

record PhoneAction(Guid Session, Guid Revision, Guid RequestId, string ButtonId, string? Intent, int? Value = null);
record ActionResult(bool Ok, string Message, SystemState? System = null, ObsState? Obs = null, SpotifyState? Spotify = null);
record PhoneButton(string Id, string Name, string Icon, string Action, bool Configured, string? Detail, string? Reason = null, bool Hidden = false);
record PanelState(Guid Session, Guid Revision, SystemState System, ObsState Obs, PhoneButton[] Desktop,
    PhoneButton[] ObsButtons, DiscordState Discord, PhoneButton[] DiscordButtons,
    SpotifyState Spotify, PhoneButton[] SpotifyButtons, int WhatsAppSlot, PhoneButton[] QuickAccess);

sealed class Controller(LocalStore store, WindowsSystem windows, ObsClient obs, DiscordControls discord,
    SpotifyControls spotify, ILogger<Controller> logger) : BackgroundService
{
    public static readonly string[] Icons =
        ["minus", "plus", "speaker", "globe", "folder", "obs", "layers", "mic", "record", "bolt", "star", "play",
            "discord", "headphones", "camera", "hangup", "spotify", "back", "next", "pause", "shuffle", "repeat"];
    static readonly Dictionary<string, PanelButton> SystemButtons = new[]
    {
        new PanelButton("system-volume", "Volumen de Windows", "speaker", "system-volume", ""),
        new PanelButton("system-mic-mute", "Silenciar entrada predeterminada", "mic", "system-mic-mute", ""),
        new PanelButton("system-mic", "Entrada de micrófono", "mic", "system-mic", ""),
        new PanelButton("system-sleep", "Suspender PC", "pause", "system-sleep", ""),
        new PanelButton("windows-camera", "Cámara de Windows", "camera", "open", "windows-camera"),
        new PanelButton("spotify-seek", "Posición", "play", "spotify-seek", ""),
        new PanelButton("spotify-shuffle", "Aleatorio", "shuffle", "spotify-shuffle", ""),
        new PanelButton("spotify-repeat", "Repetir", "repeat", "spotify-repeat", ""),
        new PanelButton("spotify-volume", "Volumen de Spotify", "speaker", "spotify-volume", "")
    }.ToDictionary(button => button.Id, StringComparer.Ordinal);

    readonly SemaphoreSlim commands = new(1);
    readonly SemaphoreSlim obsGate = new(1);
    readonly SemaphoreSlim spotifyGate = new(1);
    readonly object audioGate = new();
    readonly bool trace = Environment.GetEnvironmentVariable("PHONEBOX_TRACE") == "1";
    readonly Dictionary<(string, Guid), ActionResult> requests = new();
    readonly Guid session = Guid.NewGuid();
    sealed record Profiles(Guid Revision, Settings Config, PhoneButton[] Desktop, PhoneButton[] Obs,
        PhoneButton[] Discord, PhoneButton[] Spotify, PanelButton[] Quick, PhoneButton[] QuickViews)
    {
        public static Profiles From(Settings config) => new(Guid.NewGuid(), config, config.Desktop.Select(Public).ToArray(),
            config.Obs.Select(Public).ToArray(), config.Discord.Select(Public).ToArray(), config.Spotify.Select(Public).ToArray(),
            config.QuickButtons(), config.QuickButtons().Select(b => Public(b) with { Hidden = false }).ToArray());
    }
    volatile Profiles profiles = Profiles.From(store.Read("profiles.json", Settings.Default()).Migrate());
    volatile SystemState? system;
    volatile ObsState obsState = ObsState.Offline();
    volatile DiscordState discordState = new("closed");
    volatile SpotifyState spotifyState = SpotifyControls.Unavailable;
    public SystemState? Metrics => system;
    public PanelState? State
    {
        get
        {
            var current = profiles;
            if (system is not { } metrics) return null;
            var front = Hotkeys.ForegroundProcess();
            var config = current.Config;
            return new(session, current.Revision, metrics, obsState, Live(config.Desktop, current.Desktop, front),
                Live(config.Obs, current.Obs, front), discordState, Live(config.Discord, current.Discord, front),
                spotifyState, Live(config.Spotify, current.Spotify, front),
                config.WhatsAppVisible ? Math.Clamp(config.WhatsAppPosition, 0, config.Desktop.Length) : -1,
                Live(current.Quick, current.QuickViews, front));
        }
    }
    long lastPanelRequest = -10000;
    public bool UsbActive => Environment.TickCount64 - Interlocked.Read(ref lastPanelRequest) < 5000;
    public void PanelRequested() => Interlocked.Exchange(ref lastPanelRequest, Environment.TickCount64);
    public Settings Config => profiles.Config;
    public ObsState Obs => obsState;

    // Marca como no disponibles los atajos que exigen una aplicación que no está al frente.
    static PhoneButton[] Live(PanelButton[] config, PhoneButton[] views, string front)
    {
        // La configuración publicada es inmutable. Copiar solo si cambia la disponibilidad.
        PhoneButton[]? changed = null;
        for (int i = 0; i < views.Length; i++)
        {
            var view = views[i];
            if (!view.Configured || Hotkeys.Blocked(config[i], front) is not { } reason) continue;
            changed ??= (PhoneButton[])views.Clone();
            changed[i] = view with { Configured = false, Reason = reason };
        }
        return changed ?? views;
    }

    protected override Task ExecuteAsync(CancellationToken stopping) => Task.WhenAll(
        Sample(TimeSpan.FromMilliseconds(800), () =>
        {
            lock (audioGate) system = windows.Read();
            discordState = discord.Read();
            return Task.CompletedTask;
        }, stopping),
        Sample(TimeSpan.FromMilliseconds(800), async () =>
        {
            await obsGate.WaitAsync(stopping);
            try { obsState = await obs.Read(Config); }
            finally { obsGate.Release(); }
        }, stopping),
        Sample(TimeSpan.FromMilliseconds(850), async () =>
        {
            await spotifyGate.WaitAsync(stopping);
            try { spotifyState = await spotify.Read(); }
            finally { spotifyGate.Release(); }
        }, stopping));

    static async Task Sample(TimeSpan interval, Func<Task> takeSample, CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            await takeSample();
            await Task.Delay(interval, stopping);
        }
    }

    static PhoneButton Public(PanelButton button)
    {
        var reason = button.Action switch
        {
            "discord-leave" => DiscordControls.ApprovalRequired,
            "discord-sound" when button.Target.Length == 0 => "Elige un WAV en Windows.",
            "discord-sound" when !File.Exists(button.Target) => "Archivo WAV no disponible.",
            "discord-camera" when !Hotkeys.HasShortcut(button) => "No disponible en segundo plano",
            "discord-mute" or "discord-deafen" or "hotkey" when button.Target.Length == 0 => "Asigna el atajo en Windows.",
            "scene" or "mic" or "open" when button.Target.Length == 0 => "Configurar en Windows",
            _ => null
        };
        var detail = button.Action switch
        {
            "scene" or "mic" => button.Target,
            "hotkey" when button.App.Length > 0 => Hotkeys.AppName(button.App),
            "discord-sound" => DiscordControls.LocalAudio,
            "discord-mute" or "discord-deafen" or "discord-camera" => "Estado sin confirmar",
            _ => null
        };
        return new(button.Id, button.Name, button.Icon, button.Action, reason is null, detail, reason, button.Hidden);
    }

    public async Task<ActionResult> Perform(string token, PhoneAction action)
    {
        var received = Stopwatch.GetTimestamp();
        await commands.WaitAsync();
        var started = Stopwatch.GetTimestamp();
        try
        {
            if (action.Session != session || action.RequestId == Guid.Empty)
                return new(false, "La PC reinició la conexión. Revisa el estado y vuelve a pulsar.");

            var key = (token, action.RequestId);
            if (requests.TryGetValue(key, out var sent)) return sent;
            if (requests.Count >= 20_000) return new(false, "Reinicia Stream Deck para continuar enviando acciones.");
            var profile = profiles;
            if (action.Revision != profile.Revision)
                return new(false, "Cambió el perfil. Revisa los botones actualizados y vuelve a pulsar.");

            var config = profile.Config;
            var button = config.Desktop.Concat(config.Obs).Concat(config.Discord).Concat(config.Spotify).Concat(profile.Quick)
                .FirstOrDefault(item => item.Id == action.ButtonId) ?? SystemButtons.GetValueOrDefault(action.ButtonId ?? "");
            if (button is null) return new(false, "Acción sin configurar en Windows.");
            var advertised = Public(button);
            if (!advertised.Configured) return new(false, advertised.Reason ?? "Acción sin configurar en Windows.");

            var result = await Attempt(config, button, action.Intent, action.Value);
            requests.Add(key, result);
            var executed = Stopwatch.GetTimestamp();
            if (trace) logger.LogInformation("Latency {Id} {Action} waitMs={Wait:F1} executeMs={Exec:F1} afterMs={After:F1}",
                action.RequestId, button.Action, Stopwatch.GetElapsedTime(received, started).TotalMilliseconds,
                Stopwatch.GetElapsedTime(started, executed).TotalMilliseconds, Stopwatch.GetElapsedTime(executed).TotalMilliseconds);
            return result;
        }
        finally { commands.Release(); }
    }

    // Prueba desde el editor: usa el botón tal como está en pantalla, aunque no se haya guardado.
    public async Task<ActionResult> Test(PanelButton button)
    {
        await commands.WaitAsync();
        try
        {
            var advertised = Public(button);
            return advertised.Configured ? await Attempt(Config, button, null)
                : new(false, advertised.Reason ?? "Acción sin configurar.");
        }
        finally { commands.Release(); }
    }

    async Task<ActionResult> Attempt(Settings config, PanelButton button, string? intent, int? value = null)
    {
        try { return await ExecuteButton(config, button, intent, value); }
        catch (Exception ex) when (ex is ObsRejected or IOException or Win32Exception or COMException)
        {
            var message = ex is COMException ? "Windows no pudo acceder al control de audio solicitado."
                : ex is Win32Exception ? "Windows no pudo abrir el programa configurado." : ex.Message;
            return new(false, message);
        }
    }

    async Task<ActionResult> ExecuteButton(Settings config, PanelButton button, string? intent, int? value)
    {
        if (button.Action is "system-volume" or "system-mic" or "spotify-volume" && value is not (>= 0 and <= 100))
            return new(false, "Introduce un nivel entre 0 y 100.");
        if (button.Action == "system-sleep")
        {
            if (intent != "confirm") return new(false, "Confirma antes de suspender la PC.");
            WindowsSystem.Sleep();
            return new(true, "Solicitud de suspensión enviada.");
        }
        if (Hotkeys.Blocked(button, Hotkeys.ForegroundProcess()) is { } blocked)
            return new(false, blocked + ". No se cambió la ventana activa.");
        if (button.Action == "hotkey")
        {
            Hotkeys.Send(button.Target);
            return new(true, "Atajo enviado · sin confirmar");
        }
        if (button.Action.StartsWith("discord-", StringComparison.Ordinal))
            return new(true, discord.Perform(button));
        if (button.Action.StartsWith("spotify-", StringComparison.Ordinal))
        {
            await spotifyGate.WaitAsync();
            try
            {
                var message = await spotify.Perform(button.Action, value);
                spotifyState = await spotify.Read();
                return new(true, message, Spotify: spotifyState);
            }
            finally { spotifyGate.Release(); }
        }
        if (button.Action == "open")
        {
            WindowsSystem.Open(button.Target);
            return new(true, "Solicitud de apertura enviada.");
        }
        if (button.Action is "up" or "down" or "mute" or "system-volume" or "system-mic" or "system-mic-mute")
        {
            lock (audioGate)
            {
                var last = system ?? windows.Read();
                if (button.Action == "system-mic-mute")
                {
                    bool? muted = null;
                    try { muted = windows.ToggleMicMute(); }
                    catch (Exception ex) when (ex is COMException or UnauthorizedAccessException) { }
                    system = last with { MicMuted = muted };
                    if (muted == null) return new(false, "Micrófono no disponible", System: system);
                }
                else if (button.Action == "system-mic")
                    system = last with { MicGain = windows.AdjustMic(value!.Value) };
                else
                {
                    var (volume, muted) = windows.Audio(button.Action, button.Action == "system-volume" ? value : null);
                    system = last with { Volume = volume, Muted = muted };
                }
                return new(true, "Acción confirmada.", System: system);
            }
        }
        await obsGate.WaitAsync();
        try
        {
            await obs.Perform(config, button, intent);
            obsState = await obs.Read(config);
            return new(true, "Acción confirmada.", Obs: obsState);
        }
        finally { obsGate.Release(); }
    }

    public async Task<ObsCatalog> Catalog()
    {
        await obsGate.WaitAsync();
        try { return await obs.Catalog(Config); }
        finally { obsGate.Release(); }
    }

    public async Task Save(Settings candidate)
    {
        await commands.WaitAsync();
        try
        {
            var config = Config;
            if (candidate.ObsPort is < 1 or > 65535 || candidate.ObsPassword is null || candidate.ObsPassword.Length > 256)
                throw new ArgumentException("Revisa el puerto o la contraseña de OBS.");
            PanelButton[][] submitted = [candidate.Desktop, candidate.Obs, candidate.Discord, candidate.Spotify];
            if (submitted.Any(list => list is null || list.Length > (list == candidate.Spotify ? 50 : 48) || list.Any(button => button is null ||
                    button.Id is null || button.Name is null || button.Icon is null || button.Action is null ||
                    button.Target is null || button.Mode is null || button.App is null)))
                throw new ArgumentException("Revisa los campos y el límite de 48 botones (50 para Spotify).");
            var quick = candidate.QuickAccess;
            if (quick is null || quick.Length > 48 || quick.Any(b => b is null || b.Id is null || b.Action is null) ||
                quick.Select(b => b.Id).Distinct().Count() != quick.Length)
                throw new ArgumentException("Revisa los accesos rápidos repetidos o incompletos.");
            var sources = candidate.Sources().Select(b => b.Id).ToHashSet();
            if (quick.Any(b => b.Action == "reference" && !sources.Contains(b.Id)))
                throw new ArgumentException("Un acceso rápido ya no tiene destino.");
            var extra = quick.Where(b => b.Action != "reference").ToArray();
            if (extra.Any(b => b.Name is null || b.Icon is null || b.Target is null || b.Mode is null || b.App is null))
                throw new ArgumentException("Revisa los accesos personalizados.");
            candidate = candidate with { QuickAccess = quick.Select(b => b.Action == "reference" ? Settings.Reference(b.Id) : b).ToArray() };
            Validate(extra, config.QuickAccess.Where(b => b.Action != "reference").ToArray(), []);
            var all = submitted.SelectMany(list => list).Concat(extra).ToArray();
            if (all.Select(button => button.Id).Distinct().Count() != all.Length)
                throw new ArgumentException("Hay botones repetidos.");
            Validate(candidate.Desktop, config.Desktop, Settings.Default().Desktop);
            Validate(candidate.Obs, config.Obs, Settings.Default().Obs);
            Validate(candidate.Discord, config.Discord, Settings.Default().Discord);
            Validate(candidate.Spotify, config.Spotify, Settings.Default().Spotify);
            var changed = candidate.Obs.Where(button =>
                button.Action is "scene" or "mic" && button.Target.Length > 0 &&
                button.Target != config.Obs.Single(old => old.Id == button.Id).Target).ToArray();
            var reconnect = candidate.ObsPort != config.ObsPort || candidate.ObsPassword != config.ObsPassword;
            if (!reconnect && changed.Length == 0)
            {
                store.Write("profiles.json", candidate);
                profiles = Profiles.From(candidate);
                return;
            }
            await obsGate.WaitAsync();
            try
            {
                if (reconnect) obs.Dispose();
                if (changed.Length > 0)
                {
                    var catalog = await obs.Catalog(candidate);
                    foreach (var button in changed)
                    {
                        var allowed = button.Action == "scene" ? catalog.Scenes : catalog.AudioInputs;
                        if (!allowed.Contains(button.Target))
                            throw new ArgumentException($"El destino de «{button.Name}» ya no está disponible en OBS.");
                    }
                }
                store.Write("profiles.json", candidate);
                obsState = ObsState.Offline();
                profiles = Profiles.From(candidate);
            }
            catch { obs.Dispose(); throw; }
            finally { obsGate.Release(); }
        }
        finally { commands.Release(); }
    }

    static void Validate(PanelButton[] submitted, PanelButton[] current, PanelButton[] defaults)
    {
        if (defaults.Any(basis => submitted.Count(button => button.Id == basis.Id && button.Action == basis.Action) != 1))
            throw new ArgumentException("El perfil debe conservar sus botones fijos.");
        foreach (var button in submitted)
        {
            var isFixed = defaults.Any(item => item.Id == button.Id);
            if (!isFixed && !(button.IsCustom && button.Action is "open" or "hotkey"))
                throw new ArgumentException("Solo se pueden agregar botones de programa o de atajo.");
            if (string.IsNullOrWhiteSpace(button.Name) || button.Name.Length > 32 || !Icons.Contains(button.Icon) ||
                button.Target.Length > 1024 || button.Mode is not ("" or "global" or "active") || button.App.Length > 64)
                throw new ArgumentException("Revisa los nombres (1 a 32 caracteres), iconos y destinos.");
            var oldTarget = current.FirstOrDefault(item => item.Id == button.Id)?.Target;
            var shortcut = button.Target.Length == 0 || Hotkeys.TryParse(button.Target, out _);
            var valid = button.Action switch
            {
                "open" => button.Target is "" or "browser" or "explorer" or "obs" || button.Target == oldTarget ||
                    Path.IsPathFullyQualified(button.Target) && File.Exists(button.Target) &&
                    button.Target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase),
                "hotkey" or "discord-mute" or "discord-deafen" or "discord-camera" => shortcut,
                "discord-open" => button.Target is "voice" or "window",
                "discord-sound" => button.Target.Length == 0 || DiscordControls.IsSoundPath(button.Target) &&
                    (button.Target == oldTarget || File.Exists(button.Target) && new FileInfo(button.Target).Length <= 20_000_000),
                "scene" or "mic" => true,
                _ => button.Target.Length == 0
            };
            if (!valid) throw new ArgumentException($"Revisa el destino de «{button.Name}».");
        }
    }
}