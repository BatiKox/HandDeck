using System.Runtime;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace HandDeck.App;

/// <summary>
/// Po ukryciu okna do zasobnika zwalnia pamięć zajętą przez interfejs (jednorazowo, z opóźnieniem): pełne odśmiecanie
/// z kompaktowaniem sterty dużych obiektów i zmniejszenie zestawu roboczego. Nie wpływa na działanie serwera.
/// </summary>
internal static class MemoryTrimmer
{
    private static DispatcherTimer? _timer;

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("psapi.dll")]
    private static extern bool EmptyWorkingSet(IntPtr process);

    public static void Cancel() => _timer?.Stop();

    public static void TrimSoon()
    {
        _timer?.Stop();
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(5) };
        _timer.Tick += (_, _) =>
        {
            _timer?.Stop();
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            try { EmptyWorkingSet(GetCurrentProcess()); } catch { /* optymalizacja – błąd nie ma znaczenia */ }
        };
        _timer.Start();
    }
}