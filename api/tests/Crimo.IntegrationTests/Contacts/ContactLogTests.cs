using System.Collections.Concurrent;
using System.Net.Http.Json;
using Crimo.Api.Auth;
using Crimo.IntegrationTests.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Crimo.IntegrationTests.Contacts;

public class ContactLogTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    [Fact]
    public async Task Name_and_phone_never_reach_the_logs()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var logs = new LogCollector();
        await using var loggedFactory = factory.WithWebHostBuilder(builder =>
            builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        var broker = await TestBroker.CreateAsync(loggedFactory.Services);
        using var client = loggedFactory.CreateClient();
        client.DefaultRequestHeaders.Add(CsrfMiddleware.HeaderName, (await broker.LoginAsync(client)).CsrfToken);
        var contact = new { name = "Zuleica Exemplo", phone = "88977770001" };

        // Em paralelo, para passar também pela recusa do banco.
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => client.PostAsJsonAsync("/api/contacts", contact, cancellationToken)));
        using var byName = await client.GetAsync("/api/contacts?search=zuleica", cancellationToken);
        using var byPhone = await client.GetAsync("/api/contacts?search=977770001", cancellationToken);

        Assert.NotEmpty(logs.Entries);
        Assert.DoesNotContain(logs.Entries, entry =>
            entry.Contains("zuleica", StringComparison.OrdinalIgnoreCase) || entry.Contains("77770001"));
    }

    private sealed class LogCollector : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            Entries.Enqueue(state.ToString()!);
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Enqueue($"{formatter(state, exception)} {exception}");

        public void Dispose()
        {
        }
    }
}
