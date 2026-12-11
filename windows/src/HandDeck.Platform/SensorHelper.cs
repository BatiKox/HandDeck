using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using HandDeck.Core.Protocol;
using HandDeck.Core.Services;
using Microsoft.Win32.SafeHandles;

namespace HandDeck.Platform;

/// <summary>
/// Pomocniczy proces czujników (uruchamiany z uprawnieniami administratora po zgodzie UAC).
/// Zasady bezpieczeństwa: proces tylko ODCZYTUJE czujniki i nie wykonuje żadnych innych poleceń;
/// łączy się z nim wyłącznie proces macierzysty (weryfikacja PID klienta), potok ma losową nazwę i ACL
/// ograniczone do użytkownika; polecenia są ściśle walidowane (`start &lt;ms&gt;`, `stop`, `quit`).
/// </summary>
public static class SensorHelperServer
{
    public const string HelperArg = "--sensor-helper";
    public const string PipePrefix = "handdeck-sensors-";

    public static async Task RunAsync(string pipeName, int clientPid, string allowedSid, Func<ISensorService> factory,
        CancellationToken ct, TimeSpan? connectTimeout = null)
    {
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(allowedSid), PipeAccessRights.ReadWrite, AccessControlType.Allow));

        using var pipe = NamedPipeServerStreamAcl.Create(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous, 4096, 4096, security);

        using (var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            connectCts.CancelAfter(connectTimeout ?? TimeSpan.FromMinutes(2));
            await pipe.WaitForConnectionAsync(connectCts.Token);
        }
        if (!NativePipe.TryGetClientPid(pipe.SafePipeHandle, out var pid) || pid != (uint)clientPid) return; // obcy klient

        using var sensors = factory();
        var writeLock = new object();
        var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096) { AutoFlush = true, NewLine = "\n" };
        sensors.Updated += snapshot =>
        {
            try
            {
                var line = JsonSerializer.Serialize(snapshot, Json.Options);
                lock (writeLock) writer.WriteLine(line);
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException) { /* klient odszedł */ }
        };

        using var reader = new StreamReader(pipe, Encoding.UTF8, false, 256);
        try
        {
            while (!ct.IsCancellationRequested && await reader.ReadLineAsync(ct) is { } line)
            {
                if (line.Length > 32) continue; // żadne poprawne polecenie nie jest dłuższe
                var parts = line.Split(' ');
                if (parts is ["start", var ms] && int.TryParse(ms, out var interval) && interval is >= 250 and <= 60_000)
                {
                    sensors.Stop();
                    sensors.Start(interval);
                }
                else if (parts is ["stop"]) sensors.Stop();
                else if (parts is ["quit"]) break;
                // wszystko inne jest ignorowane
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException) { }
        finally
        {
            sensors.Stop();
        }
    }
}

/// <summary>Klient potoku pomocnika czujników (po stronie zwykłej aplikacji).</summary>
public sealed class SensorHelperClient : IDisposable
{
    private readonly NamedPipeClientStream _pipe;
    private readonly StreamWriter _writer;
    private readonly CancellationTokenSource _cts = new();
    private readonly object _writeLock = new();

    public event Action<StatsSnapshot>? Updated;
    public event Action? Disconnected;

    private SensorHelperClient(NamedPipeClientStream pipe)
    {
        _pipe = pipe;
        _writer = new StreamWriter(pipe, new UTF8Encoding(false), 256) { AutoFlush = true, NewLine = "\n" };
        _ = Task.Run(ReadLoopAsync);
    }

    /// <summary>
    /// Łączy się z potokiem i sprawdza, że jego serwerem jest dokładnie uruchomiony przez nas proces pomocnika
    /// (ochrona przed podstawionym potokiem o tej samej nazwie). Zwraca null przy niepowodzeniu.
    /// </summary>
    public static async Task<SensorHelperClient?> ConnectAsync(string pipeName, int? expectedServerPid, TimeSpan timeout, CancellationToken ct, string? expectedImagePath = null)
    {
        var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeout);
            await pipe.ConnectAsync(cts.Token);
            if (!NativePipe.TryGetServerPid(pipe.SafePipeHandle, out var pid) || !ServerIsExpected(pid, expectedServerPid, expectedImagePath))
            {
                pipe.Dispose();
                return null;
            }
            return new SensorHelperClient(pipe);
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or TimeoutException or UnauthorizedAccessException)
        {
            pipe.Dispose();
            return null;
        }
    }

    /// <summary>
    /// Znany PID uruchomionego pomocnika albo – gdy system nie udostępnił PID procesu z podniesionymi uprawnieniami –
    /// ścieżka pliku wykonywalnego serwera potoku musi być identyczna z naszą.
    /// </summary>
    private static bool ServerIsExpected(uint serverPid, int? expectedPid, string? expectedImagePath)
    {
        if (expectedPid is { } e) return serverPid == (uint)e;
        return expectedImagePath is not null
            && NativePipe.TryGetImagePath(serverPid) is { } path
            && string.Equals(Path.GetFullPath(path), Path.GetFullPath(expectedImagePath), StringComparison.OrdinalIgnoreCase);
    }
    public void Start(int intervalMs) => Send($"start {Math.Clamp(intervalMs, 250, 60_000)}");

    public void Stop() => Send("stop");

    public void Quit() => Send("quit");

    private void Send(string command)
    {
        try { lock (_writeLock) _writer.WriteLine(command); }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException) { }
    }

    private async Task ReadLoopAsync()
    {
        try
        {
            using var reader = new StreamReader(_pipe, Encoding.UTF8, false, 4096);
            while (await reader.ReadLineAsync(_cts.Token) is { } line)
            {
                var snap = JsonSerializer.Deserialize<StatsSnapshot>(line, Json.Options);
                if (snap is not null) Updated?.Invoke(snap);
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException or JsonException) { }
        Disconnected?.Invoke();
    }

    public void Dispose()
    {
        _cts.Cancel();
        _pipe.Dispose();
        _cts.Dispose();
    }
}

internal static partial class NativePipe
{
    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint clientPid);

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint serverPid);

    public static bool TryGetClientPid(SafePipeHandle h, out uint pid) => GetNamedPipeClientProcessId(h, out pid);

    public static bool TryGetServerPid(SafePipeHandle h, out uint pid) => GetNamedPipeServerProcessId(h, out pid);

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)] bool inherit, uint pid);

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageNameW(IntPtr process, uint flags, char[] name, ref uint size);

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);

    /// <summary>Ścieżka pliku wykonywalnego procesu (wystarcza PROCESS_QUERY_LIMITED_INFORMATION – działa także dla procesów podniesionych).</summary>
    public static string? TryGetImagePath(uint pid)
    {
        var h = OpenProcess(0x1000, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            var buf = new char[1024];
            uint size = (uint)buf.Length;
            return QueryFullProcessImageNameW(h, 0, buf, ref size) ? new string(buf, 0, (int)size) : null;
        }
        finally { CloseHandle(h); }
    }
}