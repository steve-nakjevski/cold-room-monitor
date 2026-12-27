using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace ColdRoom.Api.Tests;

/// <summary>Keeps what the server logs, so a test can wait for a line and count the lines.</summary>
public sealed class LogCollector : ILoggerProvider
{
    private readonly ConcurrentQueue<(string Category, LogLevel Level, string Message)> _entries = new();

    public IReadOnlyList<string> Of<T>(LogLevel level) =>
    [
        .. from entry in _entries
           where entry.Category == typeof(T).FullName && entry.Level == level
           select entry.Message,
    ];

    public Task WaitForAsync<T>(LogLevel level, CancellationToken cancellationToken) =>
        Poll.UntilAsync(() => Task.FromResult(Of<T>(level).Count > 0), cancellationToken);

    public ILogger CreateLogger(string categoryName) => new Collector(categoryName, _entries);

    // The first server that stops disposes this. The next server of the test still writes here.
    public void Dispose()
    {
    }

    private sealed class Collector(
        string category, ConcurrentQueue<(string Category, LogLevel Level, string Message)> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            entries.Enqueue((category, logLevel, formatter(state, exception)));
    }
}
