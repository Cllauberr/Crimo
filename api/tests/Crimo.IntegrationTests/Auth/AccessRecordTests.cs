using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Crimo.Domain.Audit;
using Crimo.Infrastructure.Identity;
using Crimo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Xunit;

namespace Crimo.IntegrationTests.Auth;

public class AccessRecordTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private const string WrongPassword = "outra senha 123";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Refused_login_login_and_logout_are_recorded_with_the_time()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        var other = await TestBroker.CreateAsync(factory.Services);
        using var client = factory.CreateClient();
        var start = DateTimeOffset.UtcNow;

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, broker, WrongPassword));
        await broker.OpenSessionAsync(client);
        Assert.Equal(HttpStatusCode.NoContent, await LogoutAsync(client));

        var records = await ReadRecordsAsync(broker);
        Assert.Equal(
            [AuditAction.LoginRefused, AuditAction.LoggedIn, AuditAction.LoggedOut],
            records.OrderBy(record => record.OccurredAt).Select(record => record.Action));
        Assert.All(records, record =>
        {
            Assert.Equal(AuditActor.System, record.Actor);
            Assert.Equal((nameof(Broker), broker.Id), (record.Entity, record.EntityId));
            Assert.InRange(record.OccurredAt, start.AddSeconds(-1), DateTimeOffset.UtcNow.AddSeconds(1));
        });
        Assert.Empty(await ReadRecordsAsync(other));
    }

    [Fact]
    public async Task Block_is_recorded_once_and_the_attempts_during_it_are_not()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = factory.CreateClient();

        for (var attempt = 0; attempt < 8; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, broker, WrongPassword));
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, broker, broker.Password));

        Assert.Equal((4, 1, 0), await CountAsync(broker));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(10)]
    public async Task Wrong_passwords_at_the_same_time_all_count_and_block_once(int attempts)
    {
        using var allChecked = new Barrier(attempts);
        await using var paused = PausingPasswordHasher.PauseAfterFirstChecks(
            factory, attempts, () => allChecked.SignalAndWait(TimeSpan.FromSeconds(30)));
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = paused.CreateClient();

        var statuses = await Task.WhenAll(Enumerable.Range(0, attempts).Select(
            _ => Task.Run(() => LoginAsync(client, broker, WrongPassword), CancellationToken)));

        Assert.All(statuses, status => Assert.Equal(HttpStatusCode.Unauthorized, status));
        Assert.Equal((4, 1, 0), await CountAsync(broker));
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, broker, broker.Password));
    }

    [Fact]
    public async Task Login_refused_only_when_the_password_is_checked_again_is_recorded_once()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        await SaveAsync(broker, user => user.PasswordHash = HashWith(100_000, broker.Password));
        await using var paused = PausingPasswordHasher.PauseAfterFirstChecks(factory, 1, () => SaveAsync(broker, user =>
        {
            user.PasswordHash = HashWith(220_000, "senha trocada no meio 456");
            user.SecurityStamp = Guid.NewGuid().ToString();
        }).GetAwaiter().GetResult());
        using var client = paused.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, broker, broker.Password));

        Assert.Equal((1, 0, 0), await CountAsync(broker));
    }

    /// <summary>A entrada certa zera os erros, e essa gravação perde para a do erro que chegou no mesmo instante.</summary>
    [Fact]
    public async Task Right_password_is_not_counted_as_wrong_when_another_attempt_is_saved_first()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        await SaveAsync(broker, user => user.AccessFailedCount = 1);
        await using var paused = PausingPasswordHasher.PauseAfterFirstChecks(
            factory, 1, () => SaveAsync(broker, user => user.AccessFailedCount = 2).GetAwaiter().GetResult());
        using var client = paused.CreateClient();

        Assert.Equal(HttpStatusCode.OK, await LoginAsync(client, broker, broker.Password));

        Assert.Equal((0, 0, 1), await CountAsync(broker));
        await using var context = TestDatabase.CreateContext();
        Assert.Equal(0, (await context.Users.SingleAsync(user => user.Id == broker.Id, CancellationToken)).AccessFailedCount);
    }

    [Fact]
    public async Task Wrong_password_that_Identity_refuses_to_count_is_still_recorded_once()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        await SaveAsync(broker, user => user.UserName = "nome com espaço");
        using var client = factory.CreateClient();

        try
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, broker, WrongPassword));
            Assert.Equal((1, 0, 0), await CountAsync(broker));
        }
        finally
        {
            await using var context = TestDatabase.CreateContext();
            await context.Users.Where(user => user.Id == broker.Id).ExecuteDeleteAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Only_the_logout_that_ended_the_sessions_is_recorded()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var phone = await broker.OpenSessionAsync(factory.CreateClient());
        using var computer = await broker.OpenSessionAsync(factory.CreateClient());

        await Task.WhenAll(LogoutAsync(phone), LogoutAsync(computer));
        Assert.Equal(HttpStatusCode.Unauthorized, await LogoutAsync(computer));

        Assert.Single(await ReadRecordsAsync(broker), record => record.Action == AuditAction.LoggedOut);
    }

    [Fact]
    public async Task Login_that_cannot_be_recorded_is_refused_without_a_session()
    {
        await using var failing = CreateFailing(dropConnection: false);
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = failing.CreateClient();

        using var response = await PostLoginAsync(client, broker, broker.Password);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.Empty(await ReadRecordsAsync(broker));
    }

    /// <summary>Com a conexão no ar, só o registro se perde. Sem ela, a saída apaga ao menos o cookie.</summary>
    [Theory]
    [InlineData(false, HttpStatusCode.Unauthorized)]
    [InlineData(true, HttpStatusCode.OK)]
    public async Task Logout_that_cannot_be_recorded_still_gets_out(bool dropConnection, HttpStatusCode otherDevice)
    {
        var failure = new FailingRecord(dropConnection) { IsOn = false };
        await using var failing = CreateFailing(failure);
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var phone = await broker.OpenSessionAsync(failing.CreateClient());
        using var computer = await broker.OpenSessionAsync(factory.CreateClient());
        failure.IsOn = true;

        Assert.Equal(HttpStatusCode.NoContent, await LogoutAsync(phone));

        Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(phone));
        Assert.Equal(otherDevice, await GetSessionStatusAsync(computer));
        Assert.DoesNotContain(await ReadRecordsAsync(broker), record => record.Action == AuditAction.LoggedOut);
    }

    [Fact]
    public async Task Unknown_email_is_only_in_the_log_and_the_log_has_no_personal_data()
    {
        using var logs = new LogCollector();
        await using var logged = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        var broker = await TestBroker.CreateAsync(factory.Services);
        var unknown = broker with { Email = $"desconhecido.{Guid.NewGuid():N}@exemplo.test" };
        using var client = logged.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, unknown, WrongPassword));
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, broker, WrongPassword));
        await broker.OpenSessionAsync(client);
        Assert.Equal(HttpStatusCode.NoContent, await LogoutAsync(client));

        Assert.Single(logs.Entries, entry => entry.Contains("o e-mail informado não tem cadastro"));
        string[] secrets =
            [unknown.Email.Split('@')[0], broker.Email.Split('@')[0], "exemplo.test", WrongPassword, broker.Password, "crimo_session="];
        Assert.All(secrets, secret => Assert.DoesNotContain(logs.Entries, entry => entry.Contains(secret)));
    }

    private WebApplicationFactory<Program> CreateFailing(bool dropConnection) => CreateFailing(new FailingRecord(dropConnection));

    private WebApplicationFactory<Program> CreateFailing(FailingRecord failure) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<CrimoDbContext>(options => options.AddInterceptors(failure))));

    private static string HashWith(int iterations, string password) =>
        new PasswordHasher<Broker>(Options.Create(new PasswordHasherOptions { IterationCount = iterations }))
            .HashPassword(new Broker { Name = "Corretor Exemplo" }, password);

    private static async Task SaveAsync(TestBroker broker, Action<Broker> change)
    {
        await using var context = TestDatabase.CreateContext();
        var saved = await context.Users.SingleAsync(user => user.Id == broker.Id, CancellationToken);
        change(saved);
        saved.ConcurrencyStamp = Guid.NewGuid().ToString();
        await context.SaveChangesAsync(CancellationToken);
    }

    private static async Task<List<AuditEntry>> ReadRecordsAsync(TestBroker broker)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.AuditEntries.Where(entry => entry.BrokerId == broker.Id).ToListAsync(CancellationToken);
    }

    private static async Task<(int Refused, int Blocked, int LoggedIn)> CountAsync(TestBroker broker)
    {
        var actions = (await ReadRecordsAsync(broker)).ConvertAll(record => record.Action);
        return (
            actions.Count(action => action == AuditAction.LoginRefused),
            actions.Count(action => action == AuditAction.LoginBlocked),
            actions.Count(action => action == AuditAction.LoggedIn));
    }

    private static Task<HttpResponseMessage> PostLoginAsync(HttpClient client, TestBroker broker, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { broker.Email, password }, CancellationToken);

    private static async Task<HttpStatusCode> LoginAsync(HttpClient client, TestBroker broker, string password)
    {
        using var response = await PostLoginAsync(client, broker, password);
        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> LogoutAsync(HttpClient client)
    {
        using var response = await client.PostAsync("/api/auth/logout", content: null, CancellationToken);
        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> GetSessionStatusAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/auth/me", CancellationToken);
        return response.StatusCode;
    }

    /// <summary>O erro vem do próprio PostgreSQL, que depois dele recusa o resto da transação.</summary>
    private sealed class FailingRecord(bool dropConnection) : DbCommandInterceptor
    {
        public bool IsOn { get; set; } = true;

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (IsOn && command.CommandText.Contains("INSERT INTO audit_entry", StringComparison.Ordinal))
            {
                if (dropConnection)
                {
                    await using var context = TestDatabase.CreateContext();
                    var processId = ((NpgsqlConnection)command.Connection!).ProcessID;
                    await context.Database.ExecuteSqlAsync($"SELECT pg_terminate_backend({processId})", cancellationToken);
                }

                command.CommandText = command.CommandText.Replace(
                    "INSERT INTO audit_entry", "INSERT INTO tabela_que_nao_existe", StringComparison.Ordinal);
            }

            return result;
        }
    }
}
