using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using PhoneBox;

const int usbPort = 43170, editorPort = 43171, wifiPort = 43172;
var editorUrl = $"http://127.0.0.1:{editorPort}";
var lanArgument = Array.IndexOf(args, "--lan");
IPAddress? lan = null;
if (lanArgument >= 0 && (lanArgument + 1 >= args.Length ||
    !IPAddress.TryParse(args[lanArgument + 1], out lan) ||
    lan is null || !IsLocalLanAddress(lan)))
{
    Console.Error.WriteLine("Indica una IPv4 privada asignada a esta PC. Ejemplo: PhoneBox.exe --lan 192.168.1.25");
    return;
}
if (args.Contains("--help"))
{
    Console.WriteLine("PhoneBox.exe [--lan IPv4-privada] [--no-editor]");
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
using var certificate = lan is null ? null : store.Certificate();
var pin = certificate is null ? "" : Convert.ToHexString(SHA256.HashData(certificate.RawData))[..20];
var pairing = new Pairing(store, pin);

var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args = [] });
builder.Configuration.Sources.Clear();
builder.Logging.AddSimpleConsole(options => options.SingleLine = true);
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 32_768;
    options.Listen(IPAddress.Loopback, usbPort, listen => listen.Protocols = HttpProtocols.Http1);
    options.Listen(IPAddress.Loopback, editorPort, listen => listen.Protocols = HttpProtocols.Http1);
    if (lan is not null) options.Listen(lan, wifiPort, listen =>
    {
        listen.Protocols = HttpProtocols.Http1;
        listen.UseHttps(certificate!);
    });
});
builder.Services.AddSingleton(store);
builder.Services.AddSingleton<WindowsSystem>();
builder.Services.AddSingleton<ObsClient>();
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
            (connection.LocalPort == usbPort &&
                (!IPAddress.IsLoopback(connection.RemoteIpAddress!) || request.Host.Value != $"127.0.0.1:{usbPort}")))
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
    wifiAddress = lan?.ToString(), usbPort, wifiPort, obs = controller.State?.Obs }));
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
app.MapPost("/editor/pick", async () =>
{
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
                    Title = "Elige el programa permitido en PhoneBox",
                    Filter = "Programas de Windows (*.exe)|*.exe",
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
app.MapPost("/api/action", async (PhoneAction action, HttpContext context) =>
    Results.Json(await controller.Perform((string)context.Items["token"]!, action)));

app.Lifetime.ApplicationStarted.Register(() =>
{
    Console.WriteLine($"Editor local: {editorUrl}");
    Console.WriteLine($"USB: adb reverse tcp:{usbPort} tcp:{usbPort}");
    Console.WriteLine(lan is null ? "Wi-Fi desactivado. Reinicia con --lan IPv4-privada para habilitarlo."
        : $"Wi-Fi: https://{lan}:{wifiPort}");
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

static bool IsLocalLanAddress(IPAddress address)
{
    var bytes = address.GetAddressBytes();
    if (bytes.Length != 4 || !(bytes[0] == 10 || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
        || (bytes[0] == 192 && bytes[1] == 168))) return false;
    return NetworkInterface.GetAllNetworkInterfaces().SelectMany(adapter => adapter.GetIPProperties().UnicastAddresses)
        .Any(item => item.Address.Equals(address));
}

record PairCode(string? Code);
