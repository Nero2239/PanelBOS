using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PhoneBox;

record ObsState(bool Connected, string? Scene, bool? Recording, bool? MicMuted, string? Error)
{
    public static ObsState Offline(string? error = null) => new(false, null, null, null, error);
}
record ObsCatalog(string[] Scenes, string[] AudioInputs);
sealed class ObsRejected(string message) : Exception(message);

sealed class ObsClient : IDisposable
{
    ClientWebSocket? socket;

    public async Task<ObsState> Read(Settings config)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(1.4));
        try
        {
            await Connect(config, deadline.Token);
            var scene = await Request("GetCurrentProgramScene", null, deadline.Token);
            var record = await Request("GetRecordStatus", null, deadline.Token);
            bool? mic = null;
            var input = config.Obs.First(button => button.Action == "mic").Target;
            if (input.Length > 0)
            {
                try
                {
                    mic = (await Request("GetInputMute", new { inputName = input }, deadline.Token))
                        .GetProperty("inputMuted").GetBoolean();
                }
                catch (ObsRejected) { }
            }
            return new(true, scene.GetProperty("currentProgramSceneName").GetString(),
                record.GetProperty("outputActive").GetBoolean(), mic, null);
        }
        catch (Exception ex) when (ConnectionFailure(ex) || ex is ObsRejected)
        {
            Dispose();
            return ObsState.Offline("Comprueba que OBS WebSocket 5.x esté habilitado y revisa el puerto y la contraseña.");
        }
    }

    public async Task<ObsCatalog> Catalog(Settings config)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        try
        {
            await Connect(config, deadline.Token);
            var scenes = await Request("GetSceneList", null, deadline.Token);
            var inputs = await Request("GetInputList", null, deadline.Token);
            return new(scenes.GetProperty("scenes").EnumerateArray()
                    .Select(item => item.GetProperty("sceneName").GetString()!).ToArray(),
                await AudioNames(inputs, deadline.Token));
        }
        catch (Exception ex) when (ConnectionFailure(ex))
        {
            Dispose();
            throw new ObsRejected("No se pudo consultar el catálogo de OBS. Revisa la conexión local.");
        }
    }

    async Task<string[]> AudioNames(JsonElement inputs, CancellationToken deadline)
    {
        var names = new List<string>();
        foreach (var item in inputs.GetProperty("inputs").EnumerateArray())
        {
            var name = item.GetProperty("inputName").GetString()!;
            try
            {
                await Request("GetInputMute", new { inputName = name }, deadline);
                names.Add(name);
            }
            catch (ObsRejected) { }
        }
        return names.ToArray();
    }

    public async Task Perform(Settings config, PanelButton button, string? intent)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try
        {
            await Connect(config, deadline.Token);
            switch (button.Action)
            {
                case "scene":
                    await Request("SetCurrentProgramScene", new { sceneName = button.Target }, deadline.Token);
                    break;
                case "mic":
                    await Request("ToggleInputMute", new { inputName = button.Target }, deadline.Token);
                    break;
                case "record":
                    var active = (await Request("GetRecordStatus", null, deadline.Token))
                        .GetProperty("outputActive").GetBoolean();
                    if (intent != (active ? "stop" : "start"))
                        throw new ObsRejected("Cambió el estado de la grabación. Revisa el panel y vuelve a pulsar.");
                    await Request(active ? "StopRecord" : "StartRecord", null, deadline.Token);
                    break;
            }
        }
        catch (Exception ex) when (ConnectionFailure(ex))
        {
            Dispose();
            throw new ObsRejected("OBS no confirmó la acción. Comprueba el estado actualizado.");
        }
    }

    async Task Connect(Settings config, CancellationToken ct)
    {
        if (socket?.State == WebSocketState.Open) return;
        Dispose();
        socket = new ClientWebSocket();
        await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{config.ObsPort}"), ct);
        var hello = await Receive(0, ct);
        string? authentication = null;
        if (hello.TryGetProperty("authentication", out var auth))
        {
            var secret = Digest(config.ObsPassword + auth.GetProperty("salt").GetString());
            authentication = Digest(secret + auth.GetProperty("challenge").GetString());
        }
        object identify = authentication is null ? new { rpcVersion = 1, eventSubscriptions = 0 }
            : new { rpcVersion = 1, eventSubscriptions = 0, authentication };
        await Send(1, identify, ct);
        await Receive(2, ct);
    }

    async Task<JsonElement> Request(string type, object? arguments, CancellationToken ct)
    {
        var id = Guid.NewGuid().ToString("N");
        object request = arguments is null ? new { requestType = type, requestId = id }
            : new { requestType = type, requestId = id, requestData = arguments };
        await Send(6, request, ct);
        var data = await Receive(7, ct);
        if (data.GetProperty("requestId").GetString() != id)
            throw new IOException("Respuesta de OBS inesperada.");
        var status = data.GetProperty("requestStatus");
        if (!status.GetProperty("result").GetBoolean())
            throw new ObsRejected(status.TryGetProperty("comment", out var comment)
                ? $"OBS rechazó la solicitud. {comment.GetString()}" : "OBS rechazó la solicitud.");
        return data.TryGetProperty("responseData", out var response) ? response : default;
    }

    Task Send(int op, object data, CancellationToken ct) => socket!.SendAsync(
        new ArraySegment<byte>(JsonSerializer.SerializeToUtf8Bytes(new { op, d = data })),
        WebSocketMessageType.Text, true, ct);

    async Task<JsonElement> Receive(int expected, CancellationToken ct)
    {
        var buffer = new byte[8192];
        using var message = new MemoryStream();
        while (true)
        {
            var frame = await socket!.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
            if (frame.MessageType != WebSocketMessageType.Text || message.Length + frame.Count > 2_000_000)
                throw new IOException("Conexión OBS cerrada o respuesta inválida.");
            message.Write(buffer, 0, frame.Count);
            if (!frame.EndOfMessage) continue;
            using var doc = JsonDocument.Parse(message.ToArray());
            if (doc.RootElement.GetProperty("op").GetInt32() == expected)
                return doc.RootElement.GetProperty("d").Clone();
            message.SetLength(0);
        }
    }

    static string Digest(string value) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    static bool ConnectionFailure(Exception ex) => ex is IOException or WebSocketException or
        OperationCanceledException or JsonException or InvalidOperationException or KeyNotFoundException;

    public void Dispose()
    {
        socket?.Dispose();
        socket = null;
    }
}
