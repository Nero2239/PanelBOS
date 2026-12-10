using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using PhoneBox;

const int usbPort = 43170, editorPort = 43171;
var editorUrl = $"http://127.0.0.1:{editorPort}";
if (args.Contains("--help"))
{
    Console.WriteLine("PhoneBox.exe [--no-editor]");
    return;
}

var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhoneBox");
var overrideDirectory = Environment.GetEnvironmentVariable("PHONEBOX_DATA_DIR");
var store = new LocalStore(string.IsNullOrWhiteSpace(overrideDirectory) ? directory : overrideDirectory);
using var instance = new Mutex(true, "Local\\PhoneBox", out var ownsInstance);
if (!ownsInstance)
{
    Console.Error.WriteLine("PhoneBox ya está abierto en esta sesión.");
    return;
}
var pairing = new Pairing(store);

var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args = [] });
builder.Configuration.Sources.Clear();
builder.Logging.AddSimpleConsole(options => options.SingleLine = true);
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 32_768;
    options.Listen(IPAddress.Loopback, usbPort, listen => listen.Protocols = HttpProtocols.Http1);
    options.Listen(IPAddress.Loopback, editorPort, listen => listen.Protocols = HttpProtocols.Http1);
});
builder.Services.AddSingleton(store);
builder.Services.AddHostedService<UsbConnection>();
builder.Services.AddSingleton<WindowsSystem>();
builder.Services.AddSingleton<ObsClient>();
builder.Services.AddSingleton<DiscordControls>();
builder.Services.AddSingleton<SpotifyControls>();
builder.Services.AddSingleton<Controller>();
builder.Services.AddHostedService(services => services.GetRequiredService<Controller>());
var app = builder.Build();
var controller = app.Services.GetRequiredService<Controller>();
var assets = typeof(Controller).Assembly;
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.XFrameOptions = "DENY";
    var request = context.Request;
    var connection = context.Connection;
    if (connection.LocalPort == editorPort)
    {
        if (request.Host.Value != $"127.0.0.1:{editorPort}" ||
            !IPAddress.IsLoopback(connection.RemoteIpAddress!) ||
            (request.Path.StartsWithSegments("/editor") && request.Method != "GET" &&
             (request.Headers["Origin"] != editorUrl || request.Headers["X-PhoneBox-Editor"] != "1")))
        {
            context.Response.StatusCode = 403;
            return;
        }
        context.Response.Headers.ContentSecurityPolicy =
            "default-src 'self'; style-src 'self' 'unsafe-inline'; base-uri 'none'; frame-ancestors 'none'";
    }
    else
    {
        if (!request.Path.StartsWithSegments("/api") ||
            !IPAddress.IsLoopback(connection.RemoteIpAddress!) || request.Host.Value != $"127.0.0.1:{usbPort}")
        {
            context.Response.StatusCode = 404;
            return;
        }

        if (request.Path != "/api/pair")
        {
            var header = request.Headers.Authorization.ToString();
            if (!header.StartsWith("Bearer ", StringComparison.Ordinal) || !pairing.Contains(header[7..]))
            {
                context.Response.StatusCode = 401;
                return;
            }
            context.Items["token"] = header[7..];
        }
    }
    await next(context);
});

app.MapGet("/", () => Asset("editor/index.html"));
app.MapGet("/editor.js", () => Asset("editor/editor.js"));
app.MapGet("/editor.css", () => Asset("editor/editor.css"));
app.MapGet("/panel/{file}", (string file) => file is "demo.html" or "panel.js" or "panel.css" or "nozomi.png" or "icons.js"
    ? Asset("panel/" + file) : Results.NotFound());
app.MapGet("/editor/config", () => Results.Json(new { config = controller.Config, icons = Controller.Icons,
    usbPort, obs = controller.State?.Obs }));
app.MapGet("/editor/status", () => Results.Json(controller.State?.Obs));
app.MapPost("/editor/pair", () => Results.Json(pairing.NewCode()));
app.MapPost("/editor/revoke", () => { pairing.Revoke(); return Results.NoContent(); });
app.MapGet("/editor/catalog", async () =>
{
    try { return Results.Json(await controller.Catalog()); }
    catch (ObsRejected ex) { return Results.Json(new { error = ex.Message }, statusCode: 409); }
});
app.MapPut("/editor/config", async (Settings settings) =>
{
    try { await controller.Save(settings); return Results.NoContent(); }
    catch (Exception ex) when (ex is ArgumentException or ObsRejected)
    { return Results.Json(new { error = ex.Message }, statusCode: 400); }
});
var picker = new SemaphoreSlim(1);
app.MapPost("/editor/pick", async (string? kind) =>
{
    if (kind is not (null or "audio")) return Results.BadRequest();
    if (!await picker.WaitAsync(0)) return Results.Conflict();
    try
    {
        var result = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                using var dialog = new System.Windows.Forms.OpenFileDialog
                {
                    Title = kind == "audio" ? "Elige un sonido local para PhoneBox" : "Elige el programa permitido en PhoneBox",
                    Filter = kind == "audio" ? "Audio WAV (*.wav)|*.wav" : "Programas de Windows (*.exe)|*.exe",
                    CheckFileExists = true,
                    RestoreDirectory = true
                };
                using var owner = new System.Windows.Forms.Form { TopMost = true, ShowInTaskbar = false, Opacity = 0 };
                owner.Show();
                result.SetResult(dialog.ShowDialog(owner) == System.Windows.Forms.DialogResult.OK ? dialog.FileName : null);
            }
            catch (Exception ex) { result.SetException(ex); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return Results.Json(new { path = await result.Task });
    }
    finally { picker.Release(); }
});

app.MapPost("/api/pair", (PairCode request) => pairing.Pair(request.Code) is { } token
    ? Results.Json(new { token }) : Results.Json(new { error = "Código incorrecto, usado o vencido. Genera otro en Windows." }, statusCode: 403));
app.MapGet("/api/state", () => controller.State is { } state ? Results.Json(state) : Results.StatusCode(503));
app.MapGet("/api/spotify/cover/{id}", (string id, SpotifyControls spotify) =>
    spotify.Cover(id) is { } cover ? Results.Json(cover) : Results.NotFound());
app.MapPost("/api/action", async (PhoneAction action, HttpContext context) =>
    Results.Json(await controller.Perform((string)context.Items["token"]!, action)));

app.Lifetime.ApplicationStarted.Register(() =>
{
    Console.WriteLine($"Editor local: {editorUrl}");
    Console.WriteLine($"USB: adb reverse tcp:{usbPort} tcp:{usbPort}");
    if (args.Contains("--no-editor")) return;
    try { using var browser = Process.Start(new ProcessStartInfo(editorUrl) { UseShellExecute = true }); }
    catch (System.ComponentModel.Win32Exception) { }
});
await app.RunAsync();

IResult Asset(string name)
{
    var stream = assets.GetManifestResourceStream(name.Replace('\\', '/'))
        ?? assets.GetManifestResourceStream(name.Replace('/', '\\'));
    if (stream is null) return Results.NotFound();
    var type = Path.GetExtension(name) switch
    {
        ".html" => "text/html; charset=utf-8",
        ".js" => "text/javascript; charset=utf-8",
        ".css" => "text/css; charset=utf-8",
        ".png" => "image/png",
        _ => "application/octet-stream"
    };
    return Results.Stream(stream, type);
}

record PairCode(string? Code);
