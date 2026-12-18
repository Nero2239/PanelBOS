using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.DataProtection;
using PhoneBox;

// El puerto 43171 sirve la demostración y el retorno local de Spotify. La API de configuración existe únicamente para las pruebas.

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
var dataDirectory = string.IsNullOrWhiteSpace(overrideDirectory) ? directory : overrideDirectory;
var store = new LocalStore(dataDirectory);
// Copia única de los perfiles anteriores antes de que esta versión escriba sobre ellos.
store.Backup("profiles.json", "profiles.antes-0.2.json");
var pairing = new Pairing(store);

var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args = [] });
builder.Configuration.Sources.Clear();
builder.Logging.AddSimpleConsole(options => options.SingleLine = true);
// Evita que el registro de peticiones incluya parámetros del retorno OAuth.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 32_768;
    options.Listen(IPAddress.Loopback, usbPort, listen => listen.Protocols = HttpProtocols.Http1);
    options.Listen(IPAddress.Loopback, localPort, listen => listen.Protocols = HttpProtocols.Http1);
});
builder.Services.AddSingleton(store);
var protection = builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDirectory, "keys")))
    .ProtectKeysWithDpapi();
// Conservar el aislamiento original de Spotify aunque el inicio automático cambie el directorio.
const string scopeFile = "spotify-protection-scope.json";
var savedScope = store.Read(scopeFile, "");
if (savedScope.Length > 0) protection.SetApplicationName(savedScope);
builder.Services.AddSingleton(services => new SpotifyLibrary(store,
    services.GetRequiredService<IDataProtectionProvider>(), localUrl + "/spotify/callback"));
if (!testApi) builder.Services.AddHostedService<UsbConnection>();
builder.Services.AddSingleton<WindowsSystem>();
builder.Services.AddSingleton<UsbMicrophone>();
builder.Services.AddSingleton<ObsClient>();
builder.Services.AddSingleton<DiscordControls>();
builder.Services.AddSingleton<SpotifyControls>();
builder.Services.AddSingleton<Controller>();
builder.Services.AddHostedService(services => services.GetRequiredService<Controller>());
await using var app = builder.Build();
if (savedScope.Length == 0 && app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<DataProtectionOptions>>()
    .Value.ApplicationDiscriminator is { Length: > 0 } scope)
    store.Write(scopeFile, scope);
var controller = app.Services.GetRequiredService<Controller>();
var microphone = app.Services.GetRequiredService<UsbMicrophone>();
var spotifyLibrary = app.Services.GetRequiredService<SpotifyLibrary>();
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
            request.Path.StartsWithSegments("/api/spotify/library") ||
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
    // Hasta 10 000 identificadores, solo para la cola autenticada.
    if (request.Path == "/api/spotify/library/play" &&
        context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
        limit.MaxRequestBodySize = 262144;
    await next(context);
});

app.MapGet("/panel/{file}", (string file) => file is "demo.html" or "spotify-library.js" or "aero.css" or "aero.js" or "panel.js" or "panel.css" or "clock.js" or "clock.css" or "nozomi-clock.png" or "nozomi.png" or "Nozomi_Saludo.webp" or "icons.js"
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

app.MapGet("/spotify/callback", async (HttpContext ctx) =>
{
    if (ctx.Connection.LocalPort != localPort) return Results.NotFound();
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    try
    {
        await spotifyLibrary.Complete(ctx.Request.Query["state"], ctx.Request.Query["code"], ctx.RequestAborted);
        return Results.Text("Spotify vinculado. Puedes cerrar esta pestaña y volver a Stream Deck.");
    }
    catch (Exception ex) when (ex is ArgumentException or IOException or HttpRequestException or OperationCanceledException
        or System.Security.Cryptography.CryptographicException or JsonException)
    {
        var message = ex is ArgumentException or IOException ? ex.Message : "No se pudo completar la autorización de Spotify.";
        return Results.Text(message, statusCode: 400);
    }
});
app.MapGet("/api/spotify/library/status", () => Results.Json(new { linked = spotifyLibrary.Linked, historyAllowed = spotifyLibrary.HistoryAllowed, libraryVersion = 2 }));
app.MapPost("/api/spotify/library/search", (SpotifySearch query, CancellationToken stop) =>
    SpotifyResult(async () => Results.Json(await spotifyLibrary.Search(query.Query, stop))));
app.MapPost("/api/spotify/library/playlists", (SpotifyPage page, CancellationToken stop) =>
    SpotifyResult(async () => Results.Json(await spotifyLibrary.Playlists(page.Offset, stop))));
app.MapPost("/api/spotify/library/playlist-tracks", (SpotifyTracks page, CancellationToken stop) =>
    SpotifyResult(async () => Results.Json(await spotifyLibrary.PlaylistTracks(page.Id, page.Offset, stop))));
app.MapGet("/api/spotify/library/recent", (CancellationToken stop) =>
    SpotifyResult(async () => Results.Json(await spotifyLibrary.Recent(stop))));
app.MapPost("/api/spotify/library/open", (SpotifySelection selection) =>
    SpotifyResult(() =>
    {
        spotifyLibrary.Open(selection);
        return Task.FromResult(Results.Json(new { message = "Spotify se abrió en Windows." }));
    }));
app.MapGet("/api/spotify/library/art/{id}", (string id, CancellationToken stop) =>
    SpotifyResult(async () => await spotifyLibrary.Art(id, stop) is { } data ? Results.Json(new { data }) : Results.NotFound()));
app.MapPost("/api/spotify/library/play", (SpotifySelection selection, CancellationToken stop) =>
    SpotifyResult(async () =>
    {
        await spotifyLibrary.Play(selection, stop);
        return Results.Json(new { message = "Spotify aceptó la solicitud." });
    }));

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
    using var tray = new TrayContext(controller, pairing, openRequested, microphone, spotifyLibrary);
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

static async Task<IResult> SpotifyResult(Func<Task<IResult>> run)
{
    try { return await run(); }
    catch (Exception ex) when (ex is ArgumentException or IOException)
    { return Results.Json(new { error = ex.Message }, statusCode: 400); }
    catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException or KeyNotFoundException)
    { return Results.Json(new { error = "Spotify no respondió a tiempo o devolvió datos inesperados." }, statusCode: 502); }
}

record PairCode(string? Code);
record SpotifySearch(string? Query);
record SpotifyPage(int Offset);
record SpotifyTracks(string? Id, int Offset);
