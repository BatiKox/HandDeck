using System.Windows;

namespace HandDeck.App.Services;

/// <summary>Przekazywanie pracy na wątek UI (zdarzenia serwera i czujników przychodzą z wątków roboczych).</summary>
internal static class Ui
{
    public static void Post(Action action)
    {
        var d = Application.Current?.Dispatcher;
        if (d is null || d.HasShutdownStarted) return;
        if (d.CheckAccess()) action();
        else d.BeginInvoke(action);
    }
}
