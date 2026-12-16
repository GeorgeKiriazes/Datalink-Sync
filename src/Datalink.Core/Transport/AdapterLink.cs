using System.Diagnostics;
using System.IO.Ports;
using System.Runtime.InteropServices;
using Datalink.Core.Protocol;
using Microsoft.Win32;

namespace Datalink.Core.Transport;

/// <param name="Fraction">0 to 1.</param>
public sealed record SendProgress(double Fraction, string Step, string? Detail = null);

/// <summary>Anything packets can be sent to: the adapter or a CRT monitor.</summary>
public interface IWatchLink : IDisposable
{
    /// <summary>Connects and checks that the adapter is there.</summary>
    Task PrepareAsync(CancellationToken cancel);

    /// <summary>How long after starting the watch gets its first clock setting, so the time sent can be that much ahead.</summary>
    TimeSpan ClockDelay(IReadOnlyList<Packet> packets);

    Task SendAsync(IReadOnlyList<Packet> packets, IProgress<SendProgress>? progress, CancellationToken cancel);
}

/// <summary>
/// The Notebook Adapter, or a Pico or Arduino standing in for it. Each byte sent makes the LED flash once per bit, and
/// the adapter echoes the byte back. The echo is checked, so a loose cable is noticed at once. The watch itself cannot
/// answer: whether it received the data is shown only on its own display.
/// </summary>
/// <param name="portName">Empty: find the adapter automatically.</param>
/// <param name="lastPort">Where it was found last time, tried first.</param>
public sealed partial class AdapterLink(string portName = "", string lastPort = "") : IWatchLink
{
    // The same pauses the Ruby library uses; the watch needs them to keep up.
    static readonly TimeSpan ByteTime = TimeSpan.FromMilliseconds(25), PacketTime = TimeSpan.FromMilliseconds(250);
    // A port that has not answered by then is not an adapter. Some Bluetooth ports take much longer just to open.
    static readonly TimeSpan CheckTime = TimeSpan.FromSeconds(5);
    SerialPort? port;

    /// <summary>The port the adapter answered on.</summary>
    public string PortName => port?.PortName ?? "";

    public async Task PrepareAsync(CancellationToken cancel)
    {
        string[] all = PortNames(), likely = portName != "" ? [portName] : LikelyPorts(lastPort);
        DatalinkException? problem = null;
        // Other devices are only asked if the adapter is not where it is expected.
        foreach (var names in new[] { likely, portName != "" ? [] : all.Except(likely).ToArray() })
        {
            var time = Stopwatch.StartNew();
            var checks = names.Select(n => CheckAsync(n, cancel)).ToList();  // all at once: each takes over two seconds
            foreach (var check in checks)
            {
                try
                {
                    var answering = await check.WaitAsync(CheckTime > time.Elapsed ? CheckTime - time.Elapsed : TimeSpan.Zero, cancel);
                    if (port == null) port = answering; else answering?.Dispose();
                }
                catch (DatalinkException e) { if (names == likely) problem ??= e; }
                catch (Exception e) when (e is TimeoutException or OperationCanceledException)
                {
                    _ = check.ContinueWith(late => { if (late.IsCompletedSuccessfully) late.Result?.Dispose(); }, TaskScheduler.Default);
                }
            }
            cancel.ThrowIfCancellationRequested();
            if (port != null) return;
        }
        throw problem ?? new DatalinkException("Timex Notebook Adapter not found.\nPlease check connection to PC.");
    }

    /// <summary>The open port if an adapter answers on it, otherwise null.</summary>
    static Task<SerialPort?> CheckAsync(string name, CancellationToken cancel) => Task.Run(async () =>
    {
        var port = Open(name);
        try { if (await AnswersAsync(port, cancel)) return port; }
        catch { port.Dispose(); throw; }
        port.Dispose();
        return null;
    }, cancel);

    public TimeSpan ClockDelay(IReadOnlyList<Packet> packets)
    {
        // The clock settings always follow the sync and start packets.
        var until = packets.Take(3).ToList();
        return until.Sum(p => p.Bytes.Length) * ByteTime + (until.Count - 1) * PacketTime;
    }

    public async Task SendAsync(IReadOnlyList<Packet> packets, IProgress<SendProgress>? progress, CancellationToken cancel)
    {
        var port = this.port ?? throw new InvalidOperationException("Call PrepareAsync first.");
        int total = packets.Sum(p => p.Bytes.Length), sent = 0;
        await Task.Run(() =>
        {
            PreciseTiming(1);  // without this, Windows rounds each 25 ms pause up to about 31 ms
            try
            {
                foreach (var packet in packets)
                {
                    progress?.Report(new((double)sent / total, packet.Description));
                    foreach (byte b in packet.Bytes)
                    {
                        cancel.ThrowIfCancellationRequested();
                        long start = Stopwatch.GetTimestamp();
                        SendByte(port, b);
                        sent++;
                        if (sent % 8 == 0) progress?.Report(new((double)sent / total, packet.Description));
                        var wait = ByteTime - Stopwatch.GetElapsedTime(start);
                        if (wait > TimeSpan.Zero) Thread.Sleep(wait);
                    }
                    Thread.Sleep(PacketTime);
                }
            }
            finally { EndPreciseTiming(1); }
        }, cancel);
        progress?.Report(new(1, "Done"));
    }

    public void Dispose() => port?.Dispose();

    [LibraryImport("winmm.dll", EntryPoint = "timeBeginPeriod")] private static partial uint PreciseTiming(uint milliseconds);
    [LibraryImport("winmm.dll", EntryPoint = "timeEndPeriod")] private static partial uint EndPreciseTiming(uint milliseconds);

    static void SendByte(SerialPort port, byte b)
    {
        try
        {
            port.Write([b], 0, 1);
            int echo = port.ReadByte();
            if (echo != b) throw new DatalinkException("The adapter did not receive the data correctly. Please send again.");
        }
        catch (Exception e) when (e is TimeoutException or IOException or InvalidOperationException)
        {
            throw new DatalinkException("The connection to the adapter was lost. Check the USB cable and send again.");
        }
    }

    static SerialPort Open(string name)
    {
        var port = new SerialPort(name, 9600) { ReadTimeout = 1000, WriteTimeout = 1000, DtrEnable = true, RtsEnable = true };
        try { port.Open(); return port; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            port.Dispose();
            throw new DatalinkException(e is UnauthorizedAccessException
                ? $"{name} is in use by another program." : $"{name} could not be opened. Please check the connection to the PC.");
        }
    }

    // The original's check: 'x' is echoed, then '?' is echoed and followed by the adapter's identity.
    static async Task<bool> AnswersAsync(SerialPort port, CancellationToken cancel)
    {
        try
        {
            await Task.Delay(1100, cancel);  // the adapter only identifies itself after a second of quiet
            port.DiscardInBuffer();
            port.Write("x");
            if (port.ReadByte() != 'x') return false;
            await Task.Delay(1100, cancel);
            port.Write("?");
            if (port.ReadByte() != '?') return false;
            await Task.Delay(300, cancel);
            return port.ReadExisting().Contains("M764");
        }
        catch (Exception e) when (e is TimeoutException or IOException or InvalidOperationException) { return false; }
    }

    public static string[] PortNames() => [.. SerialPort.GetPortNames().Distinct().OrderBy(n => n.Length).ThenBy(n => n)];

    /// <summary>Where an adapter is expected, without sending anything: the port that worked last time, then any Pico.</summary>
    public static string[] LikelyPorts(string lastPort) => [.. PortNames().Where(n => n == lastPort).Union(PicoPorts())];

    /// <summary>Ports that belong to a Raspberry Pi Pico, found by its USB ID.</summary>
    public static string[] PicoPorts()
    {
        if (!OperatingSystem.IsWindows()) return [];
        var found = new List<string>();
        using var usb = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB");
        foreach (string device in usb?.GetSubKeyNames().Where(n => n.StartsWith("VID_2E8A", StringComparison.OrdinalIgnoreCase)) ?? [])
        {
            using var instances = usb!.OpenSubKey(device);
            foreach (string instance in instances?.GetSubKeyNames() ?? [])
            {
                using var key = instances!.OpenSubKey(instance)?.OpenSubKey("Device Parameters");
                if (key?.GetValue("PortName") is string port) found.Add(port);
            }
        }
        return [.. PortNames().Intersect(found)];
    }
}
