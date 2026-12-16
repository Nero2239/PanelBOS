using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using PhoneBox;

// El puerto 43171 solo sirve la demostración. La API de configuración existe únicamente para las pruebas.

// El panel real descarta su vínculo si el servidor de pruebas le responde 401.
var testApi = Environment.GetEnvironmentVariable("PHONEBOX_TEST_API") == "1";
var localPort = testApi ? 43173 : 43171;
var usbPort = testApi ? 43172 : 43170;
var localUrl = $"http://127.0.0.1:{localPort}";
var headless = args.Contains("--no-editor");
var fromStartup = args.Contains("--startup");
using var openRequested = new EventWaitHandle(false, EventResetMode.AutoReset, testApi ? "Local\\PhoneBox.TestEditor" : "Local\\PhoneBox.OpenEditor");
using var instance = new Mutex(true, testApi ? "Local\\PhoneBox.Test" : "Local\\PhoneBox", out var ownsInstance);
if (!ownsInstance)
{
    if (!headless && !fromStartup) openRequested.Set();
    return;
}
var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhoneBox");
var overrideDirectory = Environment.GetEnvironmentVariable("PHONEBOX_DATA_DIR");
if (testApi && string.IsNullOrWhiteSpace(overrideDirectory)) throw new InvalidOperationException("Se necesita un directorio de prueba separado.");
var store = new LocalStore(string.IsNullOrWhiteSpace(overrideDirectory) ? directory : overrideDirectory);
// Copia única de los perfiles anteriores antes de que esta versión escriba sobre ellos.
store.Backup("profiles.json", "profiles.antes-0.2.json");
var pairing = new Pairing(store);

var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args = [] });
builder.Configuration.Sources.Clear();
builder.Logging.AddSimpleConsole(options => options.SingleLine = true);
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 32_768;
    options.Listen(IPAddress.Loopback, usbPort, listen => listen.Protocols = HttpProtocols.Http1);
    options.Listen(IPAddress.Loopback, localPort, listen => listen.Protocols = HttpProtocols.Http1);
});
builder.Services.AddSingleton(store);
if (!testApi) builder.Services.AddHostedService<UsbConnection>();
builder.Services.AddSingleton<WindowsSystem>();
builder.Services.AddSingleton<UsbMicrophone>();
builder.Services.AddSingleton<ObsClient>();
builder.Services.AddSingleton<DiscordControls>();
builder.Services.AddSingleton<SpotifyControls>();
builder.Services.AddSingleton<Controller>();
builder.Services.AddHostedService(services => services.GetRequiredService<Controller>());
await using var app = builder.Build();
var controller = app.Services.GetRequiredService<Controller>();
var microphone = app.Services.GetRequiredService<UsbMicrophone>();
var assets = typeof(Controller).Assembly;
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.XFrameOptions = "DENY";
    var request = context.Request;
    var connection = context.Connection;
    if (connection.LocalPort == localPort)
    {
        if (request.Host.Value != $"127.0.0.1:{localPort}" ||
            !IPAddress.IsLoopback(connection.RemoteIpAddress!) ||
            (request.Path.StartsWithSegments("/editor") && request.Method != "GET" &&
             (request.Headers["Origin"] != localUrl || request.Headers["X-PhoneBox-Editor"] != "1")))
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
            if (request.Path == "/api/state") controller.PanelRequested();
        }
    }
    await next(context);
});

app.MapGet("/panel/{file}", (string file) => file is "demo.html" or "panel.js" or "panel.css" or "clock.js" or "clock.css" or "nozomi-clock.png" or "nozomi.png" or "Nozomi_Saludo.webp" or "icons.js"
    ? Asset("panel/" + file) : Results.NotFound());
if (testApi)
{
    app.MapGet("/editor/config", () => Results.Json(new { config = controller.Config, icons = Controller.Icons }));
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
}

app.MapPost("/api/pair", (PairCode request) => pairing.Pair(request.Code) is { } token
    ? Results.Json(new { token }) : Results.Json(new { error = "Código incorrecto, usado o vencido. Genera otro en Windows." }, statusCode: 403));
app.MapGet("/api/state", () => controller.State is { } state ? Results.Json(state) : Results.StatusCode(503));
app.MapGet("/api/spotify/cover/{id}", (string id, SpotifyControls spotify) =>
    spotify.Cover(id) is { } cover ? Results.Json(cover) : Results.NotFound());
app.MapPost("/api/action", async (PhoneAction action, HttpContext context) =>
    Results.Json(await controller.Perform((string)context.Items["token"]!, action)));

app.MapGet("/api/microphone", (HttpContext context) =>
    microphone.Receive(context, () => context.Items["token"] is string token && pairing.Contains(token)));

try { await app.StartAsync(); }
catch (IOException)
{
    Report($"No se pudieron abrir los puertos {usbPort} y {localPort}. Cierra la versión anterior de Stream Deck.");
    return;
}
if (headless)
{
    await app.WaitForShutdownAsync();
    return;
}
// WinForms necesita su propio hilo STA; Kestrel sigue atendiendo al teléfono en segundo plano.
var window = new Thread(() =>
{
    System.Windows.Forms.Application.SetHighDpiMode(HighDpiMode.SystemAware);
    System.Windows.Forms.Application.EnableVisualStyles();
    System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
    using var tray = new TrayContext(controller, pairing, openRequested, microphone);
    if (!fromStartup) openRequested.Set();
    System.Windows.Forms.Application.Run(tray);
});
window.SetApartmentState(ApartmentState.STA);
window.Start();
window.Join();
await app.StopAsync();

void Report(string message)
{
    if (headless || fromStartup) Console.Error.WriteLine(message);
    else MessageBox.Show(message, "Stream Deck", MessageBoxButtons.OK, MessageBoxIcon.Information);
}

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
        ".png" => "image/png", ".webp" => "image/webp",
        _ => "application/octet-stream"
    };
    return Results.Stream(stream, type);
}

record PairCode(string? Code);