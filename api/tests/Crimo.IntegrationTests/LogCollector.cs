using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Crimo.IntegrationTests;

/// <summary>Guarda tudo o que a API registra, para procurar dados que não deveriam estar lá (RNF-010).</summary>
internal sealed class LogCollector : ILoggerProvider, ILogger
{
    public ConcurrentQueue<string> Entries { get; } = new();

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
    {
        Entries.Enqueue($"{state} {ValuesOf(state)}");
        return null;
    }

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Entries.Enqueue($"{formatter(state, exception)} {ValuesOf(state)} {exception} {exception?.Message}");

    /// <summary>Os valores separados, que um log em JSON gravaria além da frase.</summary>
    private static string ValuesOf<TState>(TState state) =>
        state is IEnumerable<KeyValuePair<string, object?>> values ? string.Join(' ', values) : string.Empty;

    public void Dispose()
    {
    }
}
