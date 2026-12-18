using System.Windows;
using System.Windows.Controls;
using HandDeck.App.Localization;
using HandDeck.App.Services;
using HandDeck.App.ViewModels;
using HandDeck.Core.Logging;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using HandDeck.Platform;

namespace HandDeck.App;

public partial class App : Application
{
    private const string MutexName = @"Local\HandDeck.SingleInstance.v1";
    private const string ShowEventName = @"Local\HandDeck.ShowWindow.v1";

    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private TaskbarIcon? _tray;
    private MainWindow? _window;
    private MainViewModel? _vm;
    private MenuItem? _statusItem, _devicesItem;
    private bool _notifiedHidden;
    private CancellationTokenSource? _cts;

    public static new App Current => (App)Application.Current;

    public AppHost Host { get; private set; } = null!;
    public bool IsExiting { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Tryb pomocnika czujników (uruchamiany z uprawnieniami administratora): bez okna, ikony i blokady instancji.
        if (e.Args.Contains(SensorHelperServer.HelperArg, StringComparer.Ordinal))
        {
            RunSensorHelper(e.Args);
            return;
        }

        // Tylko jedna instancja: kolejne uruchomienie prosi pierwszą o pokazanie okna i kończy działanie.
        _mutex = new Mutex(true, MutexName, out var isFirst);
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        if (!isFirst)
        {
            _showEvent.Set();
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            Host?.Log.Add(LogCategory.Error, $"Nieobsłużony wyjątek UI: {args.Exception.Message}");
            args.Handled = true; // aplikacja nie może się niekontrolowanie zamykać
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Host?.Log.Add(LogCategory.Error, $"Nieobsłużony wyjątek: {(args.ExceptionObject as Exception)?.Message}");
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Host?.Log.Add(LogCategory.Error, $"Wyjątek zadania: {args.Exception.GetBaseException().Message}");
            args.SetObserved();
        };

        try
        {
            Host = new AppHost();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"HandDeck nie mógł się uruchomić:\n{ex.Message}", "HandDeck", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        Loc.Instance.SetLanguage(Host.Settings.Language);
        ApplyTheme(Host.Settings.Theme);
        _vm = new MainViewModel(Host);
        _window = new MainWindow(_vm);
        ApplyWindowTheme(ResolveTheme(Host.Settings.Theme));
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
        Exit += (_, _) => Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        CreateTray();
        StartShowListener();

        Host.ServerStateChanged += () => Ui.Post(UpdateTray);
        Loc.Instance.PropertyChanged += (_, _) => UpdateTray();

        await Host.StartServerAsync();
        UpdateTray();

        var background = e.Args.Contains("--background", StringComparer.OrdinalIgnoreCase) || Host.Settings.StartHidden;
        if (!background) _window.ShowAndActivate();
    }

    // ------------------------------------------------------------------ pomocnik czujników

    private static readonly System.Text.RegularExpressions.Regex PipeNameRegex =
        new("^" + SensorHelperServer.PipePrefix + "[0-9a-f]{32}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    private void RunSensorHelper(string[] args)
    {
        string? Arg(string name) => args.SkipWhile(a => a != name).Skip(1).FirstOrDefault();
        var pipe = Arg("--pipe");
        var sid = Arg("--sid");
        if (pipe is null || !PipeNameRegex.IsMatch(pipe) || !int.TryParse(Arg("--parent"), out var parentPid) || sid is null)
        {
            Shutdown(2);
            return;
        }
        System.Security.Principal.SecurityIdentifier sidObj;
        try { sidObj = new System.Security.Principal.SecurityIdentifier(sid); }
        catch (ArgumentException) { Shutdown(2); return; }

        var cts = new CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            try
            {
                // pomocnik kończy pracę razem z aplikacją macierzystą
                using var parent = System.Diagnostics.Process.GetProcessById(parentPid);
                _ = parent.WaitForExitAsync().ContinueWith(_ => cts.Cancel());
                await SensorHelperServer.RunAsync(pipe, parentPid, sidObj.Value, () => new HardwareSensorService(), cts.Token);
            }
            catch (Exception) { /* proces pomocniczy kończy się cicho */ }
            finally
            {
                Ui.Post(() => Shutdown());
            }
        });
    }

    // ------------------------------------------------------------------ motyw

    private void OnPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if (Host.Settings.Theme == "system")
            Dispatcher.InvokeAsync(() => ApplyTheme(Host.Settings.Theme));
    }

    private static string ResolveTheme(string theme)
    {
        if (theme != "system") return theme;
        var light = Microsoft.Win32.Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
        return light is 0 ? "dark" : "light";
    }

    internal static readonly string[] Accents = ["#20DFCE", "#59A9FF", "#B59BFF", "#F884BE", "#FFA469", "#FFD663"];
    private static readonly string[] LightAccents = ["#00736B", "#135EA6", "#6741B2", "#A12466", "#AD460A", "#836000"];

    public static void ApplyTheme(string theme)
    {
        var app = Application.Current;
        theme = ResolveTheme(theme);
        var dict = new ResourceDictionary { Source = new Uri($"Themes/{(theme == "light" ? "Light" : "Dark")}.xaml", UriKind.Relative) };
        var colors = theme == "light" ? LightAccents : Accents;
        var index = ((App)app).Host.Settings.AccentIndex;
        var accent = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(colors[index]);
        dict["AccentBrush"] = new System.Windows.Media.SolidColorBrush(accent);
        dict["SelectedBrush"] = new System.Windows.Media.SolidColorBrush(accent) { Opacity = .19 };
        app.Resources.MergedDictionaries[0] = dict;
#pragma warning disable WPF0001 // Fluent theme – eksperymentalne API WPF (.NET 9+)
        app.ThemeMode = theme == "light" ? ThemeMode.Light : ThemeMode.Dark;
#pragma warning restore WPF0001
        if (app is App a) a.ApplyWindowTheme(theme);
    }

    private void ApplyWindowTheme(string theme)
    {
#pragma warning disable WPF0001
        if (_window is not null) _window.ThemeMode = theme == "light" ? ThemeMode.Light : ThemeMode.Dark;
#pragma warning restore WPF0001
    }

    // ------------------------------------------------------------------ tray

    private void CreateTray()
    {
        var loc = Loc.Instance;
        var stream = GetResourceStream(new Uri("pack://application:,,,/Assets/handdeck.ico"))!.Stream;
        var menu = new ContextMenu();
        MenuItem Item(string key, Action action, bool enabled = true)
        {
            var mi = new MenuItem { Header = loc[key], IsEnabled = enabled };
            mi.Click += (_, _) => action();
            return mi;
        }

        var open = Item("tray.open", () => _window!.ShowAndActivate());
        open.FontWeight = FontWeights.SemiBold;
        _statusItem = Item("tray.status", () => { }, false);
        _devicesItem = Item("tray.devices", () => { }, false);
        menu.Items.Add(open);
        menu.Items.Add(_statusItem);
        menu.Items.Add(_devicesItem);
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("tray.qr", () => { _window!.ShowTab(Tab.Devices); _vm!.Devices.OpenPairing(); }));
        menu.Items.Add(Item("tray.restart", () => _ = Host.RestartServerAsync()));
        menu.Items.Add(Item("tray.settings", () => _window!.ShowTab(Tab.Settings)));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("tray.exit", ExitApplication));
        _openItem = open;
        _menuKeys = ["tray.open", null, null, null, "tray.qr", "tray.restart", "tray.settings", null, "tray.exit"];
        _menu = menu;

        _tray = new TaskbarIcon
        {
            Icon = new System.Drawing.Icon(stream),
            ToolTipText = "HandDeck",
            ContextMenu = menu,
            MenuActivation = PopupActivationMode.RightClick,
            NoLeftClickDelay = true,
        };
        _tray.TrayMouseDoubleClick += (_, _) => _window!.ShowAndActivate();
        _tray.ForceCreate(false);
    }

    private MenuItem? _openItem;
    private string?[]? _menuKeys;
    private ContextMenu? _menu;

    private void UpdateTray()
    {
        if (_tray is null || _menu is null || _menuKeys is null) return;
        var loc = Loc.Instance;
        for (var i = 0; i < _menuKeys.Length; i++)
            if (_menuKeys[i] is { } key && _menu.Items[i] is MenuItem mi) mi.Header = loc[key];
        var running = Host.Server is { IsRunning: true };
        var count = Host.Server?.Clients.Count ?? 0;
        var statusText = loc[running ? "tray.running" : "tray.stopped"];
        _statusItem!.Header = loc.Format("tray.status", statusText);
        _devicesItem!.Header = loc.Format("tray.devices", count);
        _tray.ToolTipText = $"HandDeck – {statusText}" + (running ? $" (:{Host.Server!.BoundPort}, {count})" : "");
    }

    public void NotifyHiddenOnce()
    {
        if (_notifiedHidden || _tray is null) return;
        _notifiedHidden = true;
        try { _tray.ShowNotification("HandDeck", Loc.Instance["tray.hidden"]); } catch { /* powiadomienie jest opcjonalne */ }
    }

    // ------------------------------------------------------------------ druga instancja

    private void StartShowListener()
    {
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        var evt = _showEvent!;
        _ = Task.Run(() =>
        {
            var handles = new[] { evt, token.WaitHandle };
            while (WaitHandle.WaitAny(handles) == 0)
                Ui.Post(() => _window?.ShowAndActivate());
        });
    }

    // ------------------------------------------------------------------ zamykanie

    public async void ExitApplication()
    {
        if (IsExiting) return;
        IsExiting = true;
        try
        {
            _cts?.Cancel();
            _tray?.Dispose();
            await Host.DisposeAsync();
        }
        catch (Exception ex)
        {
            Host?.Log.Add(LogCategory.Error, $"Błąd przy zamykaniu: {ex.Message}");
        }
        finally
        {
            _window?.Close();
            try { _mutex?.ReleaseMutex(); } catch { }
            _mutex?.Dispose();
            _showEvent?.Dispose();
            Shutdown();
        }
    }
}
