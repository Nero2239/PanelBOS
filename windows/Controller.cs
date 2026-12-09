using System.ComponentModel;
using System.Runtime.InteropServices;

namespace PhoneBox;

record PhoneAction(Guid Session, Guid Revision, Guid RequestId, string ButtonId, string? Intent);
record ActionResult(bool Ok, string Message);
record PhoneButton(string Id, string Name, string Icon, string Action, bool Configured, string? Detail);
record PanelState(Guid Session, Guid Revision, SystemState System, ObsState Obs, PhoneButton[] Desktop,
    PhoneButton[] ObsButtons);

sealed class Controller(LocalStore store, WindowsSystem windows, ObsClient obs) : BackgroundService
{
    public static readonly string[] Icons =
        ["minus", "plus", "speaker", "globe", "folder", "obs", "layers", "mic", "record", "bolt", "star", "play"];
    readonly SemaphoreSlim gate = new(1);
    readonly Dictionary<(string, Guid), ActionResult> requests = new();
    readonly Guid session = Guid.NewGuid();
    Guid revision = Guid.NewGuid();
    Settings config = store.Read("profiles.json", Settings.Default());
    volatile PanelState? state;
    public PanelState? State => state;
    public Settings Config => Volatile.Read(ref config);

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            await gate.WaitAsync(stopping);
            try { await Refresh(); }
            finally { gate.Release(); }
            await Task.Delay(800, stopping);
        }
    }

    async Task Refresh()
    {
        var system = windows.Read();
        var obsState = await obs.Read(config);
        state = new(session, revision, system, obsState, config.Desktop.Select(Public).ToArray(),
            config.Obs.Select(Public).ToArray());
    }

    static PhoneButton Public(PanelButton button) => new(button.Id, button.Name, button.Icon, button.Action,
        button.Action is not ("scene" or "mic") || button.Target.Length > 0,
        button.Action is "scene" or "mic" ? button.Target : null);

    public async Task<ActionResult> Perform(string token, PhoneAction action)
    {
        await gate.WaitAsync();
        try
        {
            if (action.Session != session || action.RequestId == Guid.Empty)
                return new(false, "La PC reinició la conexión. Revisa el estado y vuelve a pulsar.");

            var key = (token, action.RequestId);
            if (requests.TryGetValue(key, out var sent)) return sent;
            if (requests.Count >= 20_000) return new(false, "Reinicia PhoneBox para continuar enviando acciones.");
            if (action.Revision != revision)
                return new(false, "Cambió el perfil. Revisa los botones actualizados y vuelve a pulsar.");

            var button = config.Desktop.Concat(config.Obs).FirstOrDefault(item => item.Id == action.ButtonId);
            if (button is null || !Public(button).Configured) return new(false, "Acción sin configurar en Windows.");

            ActionResult result;
            try
            {
                switch (button.Action)
                {
                    case "open": WindowsSystem.Open(button.Target); break;
                    case "down":
                    case "up":
                    case "mute": windows.Audio(button.Action); break;
                    default: await obs.Perform(config, button, action.Intent); break;
                }
                result = new(true, button.Action == "open" ? "Solicitud de apertura enviada." : "Acción confirmada.");
            }
            catch (Exception ex) when (ex is ObsRejected or IOException or Win32Exception or COMException)
            {
                var message = ex is COMException ? "Windows no pudo cambiar el volumen de la salida actual."
                    : ex is Win32Exception ? "Windows no pudo abrir el programa configurado." : ex.Message;
                result = new(false, message);
            }
            requests.Add(key, result);
            await Refresh();
            return result;
        }
        finally { gate.Release(); }
    }

    public async Task<ObsCatalog> Catalog()
    {
        await gate.WaitAsync();
        try { return await obs.Catalog(config); }
        finally { gate.Release(); }
    }

    public async Task Save(Settings candidate)
    {
        await gate.WaitAsync();
        try
        {
            if (candidate.ObsPort is < 1 or > 65535 || candidate.ObsPassword is null || candidate.ObsPassword.Length > 256)
                throw new ArgumentException("Revisa el puerto o la contraseña de OBS.");
            Validate(candidate.Desktop, config.Desktop, Settings.Default().Desktop);
            Validate(candidate.Obs, config.Obs, Settings.Default().Obs);
            var changed = candidate.Obs.Where(button =>
                button.Action is "scene" or "mic" && button.Target.Length > 0 &&
                button.Target != config.Obs.Single(old => old.Id == button.Id).Target).ToArray();
            if (candidate.ObsPort != config.ObsPort || candidate.ObsPassword != config.ObsPassword)
                obs.Dispose();
            if (changed.Length > 0)
            {
                try
                {
                    var catalog = await obs.Catalog(candidate);
                    foreach (var button in changed)
                    {
                        var allowed = button.Action == "scene" ? catalog.Scenes : catalog.AudioInputs;
                        if (!allowed.Contains(button.Target))
                            throw new ArgumentException($"El destino de «{button.Name}» ya no está disponible en OBS.");
                    }
                }
                catch
                {
                    obs.Dispose();
                    throw;
                }
            }
            try { store.Write("profiles.json", candidate); }
            catch { obs.Dispose(); throw; }
            Volatile.Write(ref config, candidate);
            revision = Guid.NewGuid();
            await Refresh();
        }
        finally { gate.Release(); }
    }

    static void Validate(PanelButton[] submitted, PanelButton[] current, PanelButton[] defaults)
    {
        if (submitted is null || submitted.Length != defaults.Length ||
            submitted.Any(button => button is null) ||
            submitted.Select(button => button.Id).Distinct().Count() != defaults.Length)
            throw new ArgumentException("El perfil debe conservar sus botones.");
        foreach (var button in submitted)
        {
            var basis = defaults.FirstOrDefault(item => item.Id == button.Id);
            if (basis is null || basis.Action != button.Action || string.IsNullOrWhiteSpace(button.Name) ||
                button.Name.Length > 32 || !Icons.Contains(button.Icon) || button.Target is null ||
                button.Target.Length > 1024)
                throw new ArgumentException("Revisa los nombres, iconos y destinos de los botones.");
            if (button.Action == "open" && button.Target is not ("browser" or "explorer" or "obs") &&
                button.Target != current.Single(item => item.Id == button.Id).Target &&
                (!Path.IsPathFullyQualified(button.Target) || !button.Target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(button.Target)))
                throw new ArgumentException($"Selecciona un ejecutable existente para «{button.Name}».");
            if (button.Action is not ("open" or "scene" or "mic") && button.Target.Length > 0)
                throw new ArgumentException("Ese control tiene un destino fijo.");
        }
    }
}
