using HandDeck.Core.Logging;
using Microsoft.Extensions.Logging;

namespace HandDeck.Server;

/// <summary>
/// Przekazuje do dziennika aplikacji nieudane uzgodnienia TLS Kestrel (np. klient odrzucił certyfikat) –
/// bez tego takie połączenia są niewidoczne, bo żądanie nie dochodzi do warstwy HTTP.
/// </summary>
internal sealed class KestrelLogBridge(ActivityLog log) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) =>
        categoryName.StartsWith("Microsoft.AspNetCore.Server.Kestrel", StringComparison.Ordinal) ? new Bridge(log) : NullLogger.Instance;

    public void Dispose() { }

    private sealed class Bridge(ActivityLog log) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Debug;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (exception is null) return; // interesują nas tylko błędy (m.in. nieudane uzgodnienie TLS)
            var inner = exception.GetBaseException().Message;
            log.Add(LogCategory.Error, $"Kestrel: {formatter(state, exception)} ({exception.GetType().Name}: {inner})");
        }
    }

    private sealed class NullLogger : ILogger
    {
        public static readonly NullLogger Instance = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => false;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { }
    }
}
