using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Methi.Tests;

/// <summary>Keeps what was logged, with the values of each entry, so that a test can read it.</summary>
public sealed class RecordedLogs : ILoggerProvider
{
    private readonly ConcurrentQueue<Entry> _entries = new();

    public IReadOnlyCollection<Entry> Entries => _entries;

    public ILogger CreateLogger(string categoryName) => new Recorder(categoryName, _entries);

    public void Dispose()
    {
    }

    public sealed record Entry(string Category, LogLevel Level, string Text, IReadOnlyDictionary<string, object?> Values);

    private sealed class Recorder(string category, ConcurrentQueue<Entry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var values = state as IEnumerable<KeyValuePair<string, object?>> ?? [];
            var text = $"{formatter(state, exception)} {exception} {string.Join(' ', values.Select(pair => pair.Value))}";
            entries.Enqueue(new Entry(
                category, logLevel, text, values.DistinctBy(pair => pair.Key).ToDictionary(pair => pair.Key, pair => pair.Value)));
        }
    }
}
