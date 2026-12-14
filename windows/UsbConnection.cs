using System.ComponentModel;
using System.Diagnostics;

namespace PhoneBox;

sealed class UsbConnection(ILogger<UsbConnection> logger) : BackgroundService
{
    private const string Port = "tcp:43170";
    // El editor lo muestra porque ya no hay consola.
    public static string? Warning { get; private set; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var bundledAdb = Path.Combine(AppContext.BaseDirectory, "platform-tools", "adb.exe");
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        try
        {
            do
            {
                var adb = File.Exists(bundledAdb) ? bundledAdb : "adb.exe";
                try
                {
                    var mappings = await RunAdb(adb, stoppingToken, "reverse", "--list");
                    Warning = null;
                    if (mappings is not null && !HasMapping(mappings))
                        await RunAdb(adb, stoppingToken, "reverse", Port, Port);
                }
                catch (Win32Exception ex) when (ex.NativeErrorCode is 2 or 3)
                {
                    if (Warning is null)
                    {
                        Warning = "No se encontró ADB. Coloca platform-tools junto a PhoneBox.exe. Se volverá a intentar automáticamente.";
                        logger.LogWarning("{Warning}", Warning);
                    }
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    static bool HasMapping(string mappings) => mappings.Split('\n').Any(line =>
    {
        var fields = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return fields.Length >= 2 && fields[^2] == Port && fields[^1] == Port;
    });

    static async Task<string?> RunAdb(string adb, CancellationToken stoppingToken, params string[] arguments)
    {
        var start = new ProcessStartInfo(adb)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
        };
        // -d selecciona exclusivamente un dispositivo conectado por USB.
        start.ArgumentList.Add("-d");
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var error = process.StandardError.ReadToEndAsync(timeout.Token);
            await Task.WhenAll(output, error, process.WaitForExitAsync(timeout.Token));
            return process.ExitCode == 0 ? output.Result : null;
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(); } catch (InvalidOperationException) { }
            stoppingToken.ThrowIfCancellationRequested();
            return null;
        }
    }
}
