using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HandDeck.App.Localization;
using HandDeck.App.Services;
using HandDeck.Core.Logging;
using Microsoft.Win32;

namespace HandDeck.App.ViewModels;

public sealed record LogItem(string Time, string Category, string Message, LogCategory Kind);

public partial class LogsViewModel : ObservableObject
{
    private readonly AppHost _host;
    private LogCategory? _filter;

    public LogsViewModel(AppHost host)
    {
        _host = host;
        host.Log.Added += _ => Ui.Post(Reload);
        Loc.Instance.PropertyChanged += (_, _) => Reload();
        Reload();
    }

    private const int PageSize = 12;
    private int _page;
    private int _pages = 1;
    public LogItem[] Items { get; private set; } = [];
    public LogItem[] Recent { get; private set; } = [];
    public string PageLabel { get; private set; } = "";
    public bool IsEmpty => Items.Length == 0;
    [ObservableProperty] private string _search = "";
    [ObservableProperty] private bool _today;
    partial void OnSearchChanged(string value) => ResetPage();
    partial void OnTodayChanged(bool value) => ResetPage();
    private void ResetPage() { _page = 0; Reload(); }
    private bool CanPrevious() => _page > 0;
    private bool CanNext() => _page + 1 < _pages;
    [RelayCommand(CanExecute = nameof(CanPrevious))] private void Previous() { _page--; Reload(); }
    [RelayCommand(CanExecute = nameof(CanNext))] private void Next() { _page++; Reload(); }

    [ObservableProperty] private string _message = "";

    public bool FilterAll { get => _filter is null; set { if (value) SetFilter(null); } }
    public bool FilterConnection { get => _filter == LogCategory.Connection; set { if (value) SetFilter(LogCategory.Connection); } }
    public bool FilterError { get => _filter == LogCategory.Error; set { if (value) SetFilter(LogCategory.Error); } }
    public bool FilterAction { get => _filter == LogCategory.Action; set { if (value) SetFilter(LogCategory.Action); } }
    public bool FilterSecurity { get => _filter == LogCategory.Security; set { if (value) SetFilter(LogCategory.Security); } }

    private void SetFilter(LogCategory? f)
    {
        _filter = f;
        foreach (var n in new[] { nameof(FilterAll), nameof(FilterConnection), nameof(FilterError), nameof(FilterAction), nameof(FilterSecurity) })
            OnPropertyChanged(n);
        ResetPage();
    }

    private LogItem Map(LogEntry e) => new(e.Time.ToString("yyyy-MM-dd HH:mm:ss"), Loc.Instance["cat." + e.Category], e.Message, e.Category);

    private void Reload()
    {
        var entries = _host.Log.Snapshot();
        Recent = entries.TakeLast(2).Reverse().Select(Map).ToArray();
        var query = Search.Trim();
        var matches = entries.Reverse()
            .Where(e => (_filter is null || _filter == e.Category) && (!Today || e.Time.LocalDateTime.Date == DateTime.Today))
            .Where(e => query.Length == 0 || e.Message.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || e.Time.ToString("yyyy-MM-dd HH:mm:ss").Contains(query))
            .Take(500).ToArray();
        _pages = Math.Max(1, (matches.Length + PageSize - 1) / PageSize);
        _page = Math.Clamp(_page, 0, _pages - 1);
        PreviousCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
        PageLabel = $"{_page + 1} / {_pages}";
        Items = matches.Skip(_page * PageSize).Take(PageSize).Select(Map).ToArray();
        OnPropertyChanged(nameof(Recent));
        OnPropertyChanged(nameof(PageLabel));
        OnPropertyChanged(nameof(Items));
        OnPropertyChanged(nameof(IsEmpty));
    }

    [RelayCommand]
    private void Export()
    {
        var dlg = new SaveFileDialog
        {
            FileName = $"handdeck-logs-{DateTime.Now:yyyyMMdd-HHmm}",
            Filter = "Text (*.txt)|*.txt|JSON (*.json)|*.json",
            DefaultExt = ".txt",
        };
        if (dlg.ShowDialog() != true) return;
        try
        {
            _host.Log.Export(dlg.FileName, dlg.FileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase));
            Message = Loc.Instance.Format("logs.exported", dlg.FileName);
        }
        catch (Exception ex)
        {
            Message = ex.Message;
        }
    }
}
