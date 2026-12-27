using System.Collections.Concurrent;
using System.Text.Json;
using Crimo.Application.Jobs;
using Crimo.Infrastructure.Jobs;
using Crimo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Crimo.IntegrationTests.Jobs;

public sealed class JobRunnerTests : IClassFixture<CrimoApiFactory>, IAsyncDisposable
{
    private readonly ManualClock _clock = new();
    private readonly LogCollector _logs = new();
    private readonly TestHandler _handler = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly JobRunner _runner;

    public JobRunnerTests(CrimoApiFactory factory)
    {
        _factory = WithTestHandler(factory);
        _runner = new JobRunner(
            _factory.Services.GetRequiredService<IServiceScopeFactory>(),
            _clock,
            LoggerFactory.Create(logging => logging.AddProvider(_logs)).CreateLogger<JobRunner>());
    }

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Runs_due_jobs_from_the_oldest_to_the_newest()
    {
        await AddAsync("segundo", minutes: -1);
        await AddAsync("primeiro", minutes: -2);
        await AddAsync("amanhã", minutes: 60);

        Assert.True(await _runner.RunNextAsync(CancellationToken));
        Assert.True(await _runner.RunNextAsync(CancellationToken));
        Assert.False(await _runner.RunNextAsync(CancellationToken));

        Assert.Equal(["primeiro", "segundo"], _handler.Handled);
        Assert.Equal([JobStatus.Done, JobStatus.Done, JobStatus.Pending], (await ListAsync()).Select(job => job.Status));
    }

    [Fact]
    public async Task Failed_job_waits_longer_each_time_and_then_gives_up_once()
    {
        _handler.OnHandle = _ => throw new InvalidOperationException("Maria Exemplo não respondeu");
        await AddAsync("x");
        var waits = new List<double>();

        while (_handler.GivenUp.IsEmpty)
        {
            Assert.True(await _runner.RunNextAsync(CancellationToken));
            var job = Assert.Single(await ListAsync());
            waits.Add((job.RunAt - _clock.GetUtcNow()).TotalSeconds);

            if (job.Status == JobStatus.Pending)
            {
                Assert.False(await _runner.RunNextAsync(CancellationToken));
                _clock.Advance(job.RunAt - _clock.GetUtcNow());
            }
        }

        Assert.Equal([10, 30, 120, 300, 0], waits);
        Assert.Equal(5, _handler.Handled.Count);
        Assert.Equal(["x"], _handler.GivenUp);
        var failed = Assert.Single(await ListAsync());
        Assert.Equal((JobStatus.Failed, 5, "InvalidOperationException"), (failed.Status, failed.Attempts, failed.LastError));
        Assert.False(await _runner.RunNextAsync(CancellationToken));
        Assert.Contains(_logs.Entries, entry => entry.Contains("falhou na tentativa 5"));
        Assert.DoesNotContain(_logs.Entries, entry => entry.Contains("Maria"));
    }

    [Fact]
    public async Task Job_that_works_on_the_second_try_is_done()
    {
        _handler.OnHandle = _ => _handler.Handled.Count == 1 ? throw new HttpRequestException() : Task.CompletedTask;
        await AddAsync("x");

        await _runner.RunNextAsync(CancellationToken);
        _clock.Advance(TimeSpan.FromSeconds(10));
        await _runner.RunNextAsync(CancellationToken);

        var job = Assert.Single(await ListAsync());
        Assert.Equal((JobStatus.Done, 1, null), (job.Status, job.Attempts, job.LastError));
        Assert.Empty(_handler.GivenUp);
    }

    [Fact]
    public async Task Giving_up_is_retried_until_it_works()
    {
        _handler.OnHandle = _ => throw new HttpRequestException();
        _handler.OnGiveUp = () => _handler.GivenUp.Count == 1 ? throw new HttpRequestException() : Task.CompletedTask;
        await AddAsync("x");

        while (await _runner.RunNextAsync(CancellationToken))
        {
            _clock.Advance(TimeSpan.FromMinutes(5));
        }

        Assert.Equal(5, _handler.Handled.Count);
        Assert.Equal(2, _handler.GivenUp.Count);
        Assert.Equal(JobStatus.Failed, Assert.Single(await ListAsync()).Status);
    }

    [Fact]
    public async Task Simultaneous_runners_do_not_repeat_a_job()
    {
        _handler.OnHandle = token => Task.Delay(50, token);
        var names = Enumerable.Range(0, 8).Select(number => $"{number}").ToList();
        foreach (var name in names)
        {
            await AddAsync(name);
        }

        await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            while (await _runner.RunNextAsync(CancellationToken))
            {
            }
        }));

        Assert.Equal(names, _handler.Handled.Order());
    }

    [Fact]
    public async Task Job_interrupted_by_shutdown_returns_to_the_queue()
    {
        using var shutdown = new CancellationTokenSource();
        _handler.OnHandle = async token =>
        {
            await shutdown.CancelAsync();
            await Task.Delay(System.Threading.Timeout.Infinite, token);
        };
        await AddAsync("x");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _runner.RunNextAsync(shutdown.Token));

        var job = Assert.Single(await ListAsync());
        Assert.Equal((JobStatus.Pending, 0), (job.Status, job.Attempts));
        _handler.OnHandle = _ => Task.CompletedTask;
        Assert.True(await _runner.RunNextAsync(CancellationToken));
    }

    [Fact]
    public async Task Work_undone_by_an_error_does_not_enter_the_database()
    {
        await AddAsync("x");
        _handler.OnHandle = async token =>
        {
            await using var scope = _factory.Services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<IJobQueue>().Add(_handler.Type, new { name = "filho" }, _clock.GetUtcNow());
            throw new HttpRequestException();
        };

        await _runner.RunNextAsync(CancellationToken);

        Assert.Single(await ListAsync());
    }

    [Fact]
    public async Task Api_runs_the_jobs_by_itself()
    {
        await using var running = _factory.WithWebHostBuilder(builder => builder.UseSetting("Jobs:RunInBackground", "true"));
        _ = running.Services;
        await AddAsync("x");

        await WaitUntilHandledAsync();

        Assert.Equal(["x"], _handler.Handled);
    }

    [Fact]
    public async Task Error_during_shutdown_does_not_reach_the_log()
    {
        _handler.OnHandle = async token =>
        {
            try
            {
                await Task.Delay(System.Threading.Timeout.Infinite, token);
            }
            catch (OperationCanceledException)
            {
                throw new HttpRequestException("Maria Exemplo não respondeu");
            }
        };
        await AddAsync("x");
        await using var running = _factory.WithWebHostBuilder(builder => builder
            .UseSetting("Jobs:RunInBackground", "true")
            .ConfigureLogging(logging => logging.AddProvider(_logs)));
        var host = running.Services.GetRequiredService<IHostApplicationLifetime>();
        await WaitUntilHandledAsync();

        await running.DisposeAsync();

        Assert.True(host.ApplicationStopping.IsCancellationRequested);
        Assert.NotEmpty(_logs.Entries);
        Assert.DoesNotContain(_logs.Entries, entry => entry.Contains("Maria"));
        var job = Assert.Single(await ListAsync());
        Assert.Equal((JobStatus.Pending, 0), (job.Status, job.Attempts));
    }

    public async ValueTask DisposeAsync()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Jobs.Where(job => job.Type == _handler.Type).ExecuteDeleteAsync();
        }

        await _factory.DisposeAsync();
        _logs.Dispose();
    }

    /// <summary>Só o tipo deste teste é executado, e não os trabalhos que outros testes deixam na fila.</summary>
    private WebApplicationFactory<Program> WithTestHandler(CrimoApiFactory factory) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IJobHandler>();
            services.AddSingleton<IJobHandler>(_handler);
        }));

    private async Task AddAsync(string name, int minutes = 0)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IJobQueue>().Add(_handler.Type, new { name }, _clock.GetUtcNow().AddMinutes(minutes));
        await scope.ServiceProvider.GetRequiredService<CrimoDbContext>().SaveChangesAsync(CancellationToken);
    }

    private async Task WaitUntilHandledAsync()
    {
        for (var attempt = 0; attempt < 100 && _handler.Handled.IsEmpty; attempt++)
        {
            await Task.Delay(100, CancellationToken);
        }

        Assert.NotEmpty(_handler.Handled);
    }

    private async Task<List<Job>> ListAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.Jobs.Where(job => job.Type == _handler.Type).OrderBy(job => job.RunAt).ToListAsync(CancellationToken);
    }

    private sealed class TestHandler : IJobHandler
    {
        public string Type { get; } = $"test-{Guid.NewGuid()}";

        public ConcurrentQueue<string> Handled { get; } = new();

        public ConcurrentQueue<string> GivenUp { get; } = new();

        public Func<CancellationToken, Task> OnHandle { get; set; } = _ => Task.CompletedTask;

        public Func<Task> OnGiveUp { get; set; } = () => Task.CompletedTask;

        public Task HandleAsync(JsonElement payload, CancellationToken cancellationToken)
        {
            Handled.Enqueue(payload.GetProperty("name").GetString()!);
            return OnHandle(cancellationToken);
        }

        public Task GiveUpAsync(JsonElement payload, CancellationToken cancellationToken)
        {
            GivenUp.Enqueue(payload.GetProperty("name").GetString()!);
            return OnGiveUp();
        }
    }
}
