using System.Text;
using System.Text.Json;
using HandDeck.Core.Protocol;

namespace HandDeck.Core.Logging;

public enum LogCategory { Connection, Error, Action, Security, System }

public sealed record LogEntry(DateTimeOffset Time, LogCategory Category, string Message)
{
    public override string ToString() => $"{Time:yyyy-MM-dd HH:mm:ss} [{Category}] {Message}";
}

/// <summary>Dziennik zdarzeń w pamięci (bufor kołowy) z opcjonalnym zapisem do pliku. Bezpieczny wątkowo.</summary>
public sealed class ActivityLog
{
    private readonly object _lock = new();
    private readonly List<LogEntry> _entries = [];
    private readonly string? _directory;
    private readonly int _capacity;

    public ActivityLog(string? directory = null, int capacity = 2000)
    {
        _directory = directory;
        _capacity = capacity;
    }

    public event Action<LogEntry>? Added;

    public void Add(LogCategory category, string message)
    {
        // Ochrona przed wstrzykiwaniem znaków nowej linii z danych zewnętrznych.
        message = message.Replace('\r', ' ').Replace('\n', ' ');
        if (message.Length > 500) message = message[..500];
        var entry = new LogEntry(DateTimeOffset.Now, category, message);
        lock (_lock)
        {
            _entries.Add(entry);
            if (_entries.Count > _capacity) _entries.RemoveRange(0, _entries.Count - _capacity);
            if (_directory is not null)
            {
                try
                {
                    Directory.CreateDirectory(_directory);
                    File.AppendAllText(Path.Combine(_directory, $"handdeck-{entry.Time:yyyyMMdd}.log"), entry + Environment.NewLine, Encoding.UTF8);
                }
                catch (IOException) { /* log nie może wywracać aplikacji */ }
                catch (UnauthorizedAccessException) { }
            }
        }
        Added?.Invoke(entry);
    }

    public IReadOnlyList<LogEntry> Snapshot(LogCategory? category = null)
    {
        lock (_lock) return _entries.Where(e => category is null || e.Category == category).ToList();
    }

    public void Export(string path, bool json)
    {
        var data = Snapshot();
        if (json) File.WriteAllText(path, JsonSerializer.Serialize(data, Json.Options), Encoding.UTF8);
        else File.WriteAllLines(path, data.Select(e => e.ToString()), Encoding.UTF8);
    }
}
