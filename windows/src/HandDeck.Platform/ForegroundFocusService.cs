using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using HandDeck.Core.Logging;
using HandDeck.Core.Protocol;
using HandDeck.Core.Services;

namespace HandDeck.Platform;

/// <summary>
/// Okno na pierwszym planie: GetForegroundWindow + PID + nazwa procesu. Odpytywanie co 500 ms tylko gdy ktoś
/// subskrybuje kanał <c>focus</c> (jak mikser). Brak uprawnień specjalnych.
/// </summary>
public sealed class ForegroundFocusService : IFocusService
{
    private readonly ActivityLog? _log;
    private readonly object _lock = new();
    private Timer? _timer;
    private FocusState _state = FocusState.None;
    private string _signature = "";
    private bool _errorLogged;

    public event Action<FocusState>? Changed;

    public ForegroundFocusService(ActivityLog? log = null) => _log = log;

    public FocusState Get()
    {
        lock (_lock)
        {
            if (_timer is not null) return _state;
        }
        return Read();
    }

    public void Start()
    {
        lock (_lock)
        {
            _timer ??= new Timer(_ => Tick(), null, 0, 500);
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            _timer?.Dispose();
            _timer = null;
            _signature = "";
            _state = FocusState.None;
        }
    }

    private void Tick()
    {
        try
        {
            var next = Read();
            var sig = $"{next.ProcessId}|{next.Title}|{next.ProcessName}|{next.Available}";
            lock (_lock)
            {
                if (sig == _signature) return;
                _signature = sig;
                _state = next;
            }
            Changed?.Invoke(next);
        }
        catch (Exception ex)
        {
            if (!_errorLogged)
            {
                _errorLogged = true;
                _log?.Add(LogCategory.Error, $"Odczyt okna na pierwszym planie nieudany: {ex.Message}");
            }
        }
    }

    private static FocusState Read()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return FocusState.None;

        GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == 0) return FocusState.None;

        var title = WindowTitle(hwnd);
        string? processName = null;
        try
        {
            using var p = Process.GetProcessById((int)pid);
            processName = string.IsNullOrWhiteSpace(p.ProcessName) ? null : p.ProcessName;
        }
        catch (ArgumentException) { /* proces zakończony */ }
        catch (InvalidOperationException) { }

        if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(processName))
            return new FocusState(true, null, processName, (int)pid);

        return new FocusState(true, string.IsNullOrWhiteSpace(title) ? null : title.Trim(), processName, (int)pid);
    }

    private static string WindowTitle(IntPtr hwnd)
    {
        var len = GetWindowTextLength(hwnd);
        if (len <= 0) return "";
        var sb = new StringBuilder(len + 1);
        _ = GetWindowText(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    public void Dispose() => Stop();

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
}
