using System.Diagnostics;
using System.IO.Ports;
using System.Runtime.InteropServices;
using Datalink.Core.Protocol;
using Microsoft.Win32;

namespace Datalink.Core.Transport;

/// <param name="Fraction">0 to 1.</param>
public sealed record SendProgress(double Fraction, string Step, string? Detail = null);

/// <summary>Anything packets can be sent to: the real adapter or the simulation.</summary>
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
public sealed partial class AdapterLink(string portName) : IWatchLink
{
    // The same pauses the Ruby library uses; the watch needs them to keep up.
    static readonly TimeSpan ByteTime = TimeSpan.FromMilliseconds(25), PacketTime = TimeSpan.FromMilliseconds(250);
    SerialPort? port;

    public async Task PrepareAsync(CancellationToken cancel)
    {
        port = Open(portName);
        if (!await AnswersAsync(port, cancel)) throw new DatalinkException("Timex Notebook Adapter not found.\nPlease check connection to PC.");
    }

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

    /// <summary>True if a Notebook Adapter (or emulator) answers on this port.</summary>
    public static async Task<bool> IsAdapterAsync(string portName, CancellationToken cancel = default)
    {
        try { using var port = Open(portName); return await AnswersAsync(port, cancel); }
        catch (DatalinkException) { return false; }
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

    /// <summary>Ports that belong to a Raspberry Pi Pico, found by its USB ID without sending anything.</summary>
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

/// <summary>Sends nothing: goes through the packets quickly and reports what would have been sent.</summary>
public sealed class SimulatedLink : IWatchLink
{
    public Task PrepareAsync(CancellationToken cancel) => Task.CompletedTask;
    public TimeSpan ClockDelay(IReadOnlyList<Packet> packets) => TimeSpan.Zero;
    public void Dispose() { }

    public async Task SendAsync(IReadOnlyList<Packet> packets, IProgress<SendProgress>? progress, CancellationToken cancel)
    {
        int total = packets.Sum(p => p.Bytes.Length), sent = 0;
        foreach (var packet in packets)
        {
            progress?.Report(new((double)sent / total, packet.Description));
            await Task.Delay(Math.Clamp(1500 / packets.Count, 20, 150), cancel);
            sent += packet.Bytes.Length;
        }
        progress?.Report(new(1, "Done"));
    }

    /// <summary>A readable list of every packet with its bytes.</summary>
    public static string Describe(IEnumerable<Packet> packets) => string.Join(Environment.NewLine + Environment.NewLine,
        packets.Select((p, i) => $"{i + 1}. {p.Description} ({p.Bytes.Length} bytes)" +
            string.Concat(p.Bytes.Take(80).Chunk(20).Select(line => Environment.NewLine + "   " + string.Join(" ", line.Select(b => b.ToString("X2"))))) +
            (p.Bytes.Length > 80 ? " ..." : "")));
}
