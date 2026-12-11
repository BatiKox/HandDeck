using System.Collections.ObjectModel;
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
        host.Log.Added += e => Ui.Post(() => OnAdded(e));
        Loc.Instance.PropertyChanged += (_, _) => Reload();
        Reload();
    }

    public ObservableCollection<LogItem> Items { get; } = [];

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
        Reload();
    }

    private LogItem Map(LogEntry e) => new(e.Time.ToString("yyyy-MM-dd HH:mm:ss"), Loc.Instance["cat." + e.Category], e.Message, e.Category);

    private void Reload()
    {
        Items.Clear();
        foreach (var e in _host.Log.Snapshot(_filter).TakeLast(500).Reverse()) Items.Add(Map(e));
    }

    private void OnAdded(LogEntry e)
    {
        if (_filter is not null && e.Category != _filter) return;
        Items.Insert(0, Map(e));
        while (Items.Count > 500) Items.RemoveAt(Items.Count - 1);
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
