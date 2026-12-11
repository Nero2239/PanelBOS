using System.Buffers.Binary;
using System.Diagnostics;
using Microsoft.AspNetCore.Http.Features;

namespace PhoneBox;

sealed class UsbMicrophone : IDisposable
{
    internal const int Rate = 16000, FrameBytes = 640;
    readonly object gate = new();
    readonly byte[] acknowledgement = [1];
    readonly VirtualMicrophoneFeed virtualInput = new();
    bool active, disposed, listen, routeToSteam;
    int level, received, lost, delayed, previousSequence;
    long previousArrival;
    WaveMonitor? monitor;

    internal async Task Receive(HttpContext context, Func<bool> authorized)
    {
        var upgrade = context.Features.Get<IHttpUpgradeFeature>();
        if (upgrade?.IsUpgradableRequest != true ||
            context.Request.Headers.Upgrade != "phonebox-pcm")
        {
            context.Response.StatusCode = 400;
            return;
        }
        lock (gate)
        {
            if (active || disposed)
            {
                context.Response.StatusCode = 409;
                return;
            }
            active = true;
            level = received = lost = delayed = 0;
            previousSequence = -1;
            previousArrival = 0;
            virtualInput.Start(routeToSteam);
        }

        try
        {
            context.Response.Headers.Upgrade = "phonebox-pcm";
            using var stream = await upgrade.UpgradeAsync();
            using var idle = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
            var frame = new byte[FrameBytes + 4];
            while (authorized())
            {
                idle.CancelAfter(900);
                await stream.ReadExactlyAsync(frame, idle.Token);
                var sequence = BinaryPrimitives.ReadInt32LittleEndian(frame);
                if (!Accept(sequence, frame.AsSpan(4))) break;
                await stream.WriteAsync(acknowledgement, idle.Token);
                await stream.FlushAsync(idle.Token);
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException) { }
        finally
        {
            lock (gate)
            {
                active = false;
                level = 0;
                virtualInput.Stop();
                monitor?.Dispose();
                monitor = null;
                listen = false;
            }
        }
    }

    bool Accept(int sequence, ReadOnlySpan<byte> pcm)
    {
        lock (gate)
        {
            if (disposed || sequence < 0 || sequence <= previousSequence) return false;
            var now = Stopwatch.GetTimestamp();
            if (previousArrival != 0 && Stopwatch.GetElapsedTime(previousArrival, now).TotalMilliseconds >= 45)
                delayed++;
            lost = (int)Math.Min(int.MaxValue, (long)lost + sequence - previousSequence - 1);
            previousSequence = sequence;
            previousArrival = now;
            received++;
            var peak = 0;
            for (int position = 0; position < pcm.Length; position += 2)
                peak = Math.Max(peak, Math.Abs((int)BinaryPrimitives.ReadInt16LittleEndian(pcm[position..])));
            level = Math.Min(100, peak * 100 / 32768);
            virtualInput.Send(pcm);
            if (listen && monitor?.Send(pcm) == false)
            {
                monitor.Dispose();
                monitor = null;
                listen = false;
            }
            return true;
        }
    }

    internal string VirtualInputStatus => virtualInput.Status;

    internal Snapshot Status
    {
        get
        {
            lock (gate)
                return new(active && received > 0, level, received, lost, delayed, listen, active, routeToSteam);
        }
    }

    internal void SetSteamRoute(bool enabled)
    {
        lock (gate)
        {
            if (!active && !disposed) routeToSteam = enabled;
        }
    }

    internal bool SetListen(bool enabled)
    {
        lock (gate)
        {
            if (enabled == listen) return true;
            if (enabled)
            {
                var output = WaveMonitor.Open();
                if (output is null) return false;
                monitor = output;
            }
            else
            {
                monitor?.Dispose();
                monitor = null;
            }
            listen = enabled;
            return true;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            virtualInput.Dispose();
            monitor?.Dispose();
            monitor = null;
            listen = false;
        }
    }

    internal record Snapshot(bool Active, int Level, int Received, int Lost, int Delayed, bool Listening, bool SessionOpen, bool RouteToSteam);
}
