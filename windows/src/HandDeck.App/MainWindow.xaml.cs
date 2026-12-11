using System.ComponentModel;
using System.Windows;
using HandDeck.App.ViewModels;

namespace HandDeck.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        DataContext = _vm = vm;
        IsVisibleChanged += (_, _) => UpdateActivity();
        StateChanged += (_, _) => UpdateActivity();
    }

    public void ShowTab(Tab tab)
    {
        _vm.Selected = tab;
        ShowAndActivate();
    }

    public void ShowAndActivate()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true; // wymusza wysunięcie na wierzch, gdy proces działa w tle
        Topmost = false;
        Focus();
    }

    private void UpdateActivity()
    {
        var visible = IsVisible && WindowState != WindowState.Minimized;
        _vm.SetWindowVisible(visible);
        if (visible) MemoryTrimmer.Cancel();
        else MemoryTrimmer.TrimSoon(); // aplikacja w zasobniku nie powinna trzymać pamięci po użyciu okna
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // X domyślnie tylko ukrywa okno – aplikacja i serwer działają dalej w zasobniku.
        if (!App.Current.IsExiting)
        {
            e.Cancel = true;
            if (App.Current.Host.Settings.CloseBehavior == "exit") App.Current.ExitApplication();
            else
            {
                Hide();
                App.Current.NotifyHiddenOnce();
            }
        }
        base.OnClosing(e);
    }
}
