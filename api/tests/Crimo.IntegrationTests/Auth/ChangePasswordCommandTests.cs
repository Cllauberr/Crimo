using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Crimo.Api.Auth;
using Crimo.Domain.Audit;
using Crimo.Infrastructure.Identity;
using Crimo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Xunit;

namespace Crimo.IntegrationTests.Auth;

public class ChangePasswordCommandTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private const string NewPassword = " outra senha fictícia 456 ";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Changing_the_password_ends_every_open_session_of_that_broker_only()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        var other = await TestBroker.CreateAsync(factory.Services);
        using var phone = await broker.OpenSessionAsync(factory.CreateClient());
        using var computer = await broker.OpenSessionAsync(factory.CreateClient());
        using var otherClient = await other.OpenSessionAsync(factory.CreateClient());
        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(phone));

        var (exitCode, output) = await RunAsync(factory.Services, broker.Email, NewPassword, NewPassword);

        Assert.Equal(0, exitCode);
        Assert.Contains("Senha trocada.", output);
        Assert.DoesNotContain(NewPassword.Trim(), output);
        Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(phone));
        using var write = await computer.PostAsync("/api/auth/logout", content: null, CancellationToken);
        Assert.False(write.IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(computer));
        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(otherClient));

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(phone, broker));
        Assert.Equal(HttpStatusCode.OK, await LoginAsync(phone, broker with { Password = NewPassword }));
        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(phone));
        using var otherAgain = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, await LoginAsync(otherAgain, other));
    }

    [Fact]
    public async Task Change_is_audited_without_the_password()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);

        await RunAsync(factory.Services, broker.Email, NewPassword, NewPassword);

        await using var context = TestDatabase.CreateContext();
        var entry = await context.AuditEntries.SingleAsync(item => item.BrokerId == broker.Id, CancellationToken);
        Assert.Equal(
            (AuditActor.System, "PasswordChanged", "Broker", broker.Id),
            (entry.Actor, entry.Action.ToString(), entry.Entity, entry.EntityId));
    }

    [Fact]
    public async Task Change_ends_the_temporary_block()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = factory.CreateClient();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await LoginAsync(client, broker with { Password = "senha errada 123" });
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, broker));

        await RunAsync(factory.Services, broker.Email, NewPassword, NewPassword);

        Assert.Equal(HttpStatusCode.OK, await LoginAsync(client, broker with { Password = NewPassword }));
    }

    [Theory]
    [InlineData("As senhas são diferentes.", NewPassword, "outra senha fictícia 456")]
    [InlineData("de 12 a 256 caracteres", "curta", "curta")]
    [InlineData("de 12 a 256 caracteres", "              ", "              ")]
    [InlineData("Troca cancelada.", "", "")]
    [InlineData("As senhas são diferentes.", NewPassword, "")]
    public async Task Refused_password_changes_nothing(string expected, string first, string second)
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = await broker.OpenSessionAsync(factory.CreateClient());

        var (exitCode, output) = await RunAsync(factory.Services, broker.Email, first, second);

        Assert.Equal(1, exitCode);
        Assert.Contains(expected, output);
        Assert.Contains("A senha não mudou.", output);
        await AssertNothingChangedAsync(broker, client);
    }

    [Fact]
    public async Task Password_longer_than_the_login_accepts_is_refused()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = await broker.OpenSessionAsync(factory.CreateClient());
        var password = new string('a', LoginRequest.MaxLength + 1);

        var (exitCode, _) = await RunAsync(factory.Services, broker.Email, password, password);

        Assert.Equal(1, exitCode);
        await AssertNothingChangedAsync(broker, client);
    }

    [Theory]
    [InlineData("ninguem@exemplo.test")]
    [InlineData("")]
    public async Task Unknown_broker_is_refused_before_asking_the_password(string email)
    {
        using var input = new StringReader($"{email}\n");
        using var output = new StringWriter();

        var exitCode = await ChangePasswordCommand.RunAsync(
            factory.Services, input, () => throw new InvalidOperationException("Não devia pedir a senha."), output);

        Assert.Equal(1, exitCode);
        Assert.Contains("Corretor não encontrado.", output.ToString());
    }

    [Fact]
    public async Task Failure_after_the_old_password_is_removed_undoes_everything()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = await broker.OpenSessionAsync(factory.CreateClient());
        await using var failing = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IPasswordHasher<Broker>>(new FailingPasswordHasher())));

        var (exitCode, output) = await RunAsync(failing.Services, broker.Email, NewPassword, NewPassword);

        Assert.Equal(1, exitCode);
        Assert.Contains("A senha não mudou.", output);
        await AssertNothingChangedAsync(broker, client);
    }

    [Fact]
    public async Task Database_down_gets_a_clear_message()
    {
        // A porta 1 recusa a conexão na hora.
        await using var offline = factory.WithWebHostBuilder(builder => builder.UseSetting(
            "ConnectionStrings:Crimo", "Host=127.0.0.1;Port=1;Database=crimo_test;Username=x;Password=x"));

        var (exitCode, output) = await RunAsync(offline.Services, "a@exemplo.test", NewPassword, NewPassword);

        Assert.Equal(1, exitCode);
        Assert.Contains("Não foi possível usar o banco.", output);
        Assert.Contains("A senha não mudou.", output);
    }

    [Fact]
    public async Task Password_does_not_reach_the_logs()
    {
        var logs = new LogCollector();
        await using var logging = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddLogging(options => options.SetMinimumLevel(LogLevel.Trace).AddProvider(logs))));
        var broker = await TestBroker.CreateAsync(logging.Services);

        var (exitCode, _) = await RunAsync(logging.Services, broker.Email, NewPassword, NewPassword);

        Assert.Equal(0, exitCode);
        Assert.NotEmpty(logs.Entries);
        Assert.DoesNotContain(logs.Entries, entry => entry.Contains(NewPassword.Trim()));
    }

    /// <summary>O login já conferiu a senha antiga quando a troca termina, e só depois abre a sessão.</summary>
    [Fact]
    public async Task Login_that_checked_the_old_password_before_the_change_gets_no_valid_session()
    {
        var hasher = new PausingPasswordHasher();
        await using var slow = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IPasswordHasher<Broker>>(hasher)));
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = slow.CreateClient();

        var login = Task.Run(() => LoginAsync(client, broker), CancellationToken);
        await hasher.Checked.Task.WaitAsync(TimeSpan.FromSeconds(30), CancellationToken);
        (int ExitCode, string) change;

        try
        {
            change = await RunAsync(factory.Services, broker.Email, NewPassword, NewPassword);
        }
        finally
        {
            hasher.Continue.Set();
        }

        Assert.Equal(0, change.ExitCode);
        Assert.Equal(HttpStatusCode.OK, await login);
        Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(client));
    }

    [Fact]
    public async Task Logins_at_the_same_time_neither_block_the_change_nor_survive_it()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        var clients = Enumerable.Range(0, 8).Select(_ => factory.CreateClient()).ToList();

        // Metade erra a senha, porque o erro também grava no corretor.
        var logins = clients.Select((client, index) => Task.Run(
            () => LoginAsync(client, index % 2 == 0 ? broker : broker with { Password = "senha errada 123" }),
            CancellationToken)).ToList();
        var (exitCode, _) = await RunAsync(factory.Services, broker.Email, NewPassword, NewPassword);
        await Task.WhenAll(logins);

        Assert.Equal(0, exitCode);

        foreach (var client in clients)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(client));
            client.Dispose();
        }

        using var renewed = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, await LoginAsync(renewed, broker with { Password = NewPassword }));
    }

    [Fact]
    public async Task Change_waits_for_who_is_writing_to_the_broker()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        await using var context = TestDatabase.CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync(CancellationToken);
        await context.Users.Where(item => item.Id == broker.Id).ExecuteUpdateAsync(
            item => item.SetProperty(user => user.AccessFailedCount, 1).SetProperty(user => user.ConcurrencyStamp, "outro"),
            CancellationToken);

        var change = Task.Run(() => RunAsync(factory.Services, broker.Email, NewPassword, NewPassword), CancellationToken);
        await WaitUntilBlockedAsync(context);
        await transaction.CommitAsync(CancellationToken);

        Assert.Equal(0, (await change).ExitCode);
    }

    [Theory]
    [InlineData("trocar-senha")]
    [InlineData("trocar-senha", "senha-no-comando")]
    [InlineData("trocar-senha", "-p=senha-no-comando")]
    public async Task Password_in_the_command_or_from_a_file_is_refused(params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet", [typeof(ChangePasswordCommand).Assembly.Location, .. arguments])
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
        };
        start.Environment["ConnectionStrings__Crimo"] = TestDatabase.ConnectionString;
        using var process = Process.Start(start)!;
        process.StandardInput.Close();

        var output = await process.StandardOutput.ReadToEndAsync(CancellationToken)
            + await process.StandardError.ReadToEndAsync(CancellationToken);
        await process.WaitForExitAsync(CancellationToken);

        Assert.Equal(1, process.ExitCode);
        Assert.Contains("direto no terminal", output);
        Assert.DoesNotContain("senha-no-comando", output);
    }

    [Fact]
    public void Hidden_input_honors_backspace_and_ignores_other_control_keys()
    {
        var keys = new Queue<ConsoleKeyInfo>(
        [
            Key('\b', ConsoleKey.Backspace), Key('a', ConsoleKey.A), Key('x', ConsoleKey.X), Key('\b', ConsoleKey.Backspace),
            Key('\0', ConsoleKey.LeftArrow), Key('\t', ConsoleKey.Tab), Key(' ', ConsoleKey.Spacebar), Key('ç', ConsoleKey.Oem1),
            Key('\r', ConsoleKey.Enter), Key('z', ConsoleKey.Z),
        ]);

        Assert.Equal("a ç", HiddenInput.ReadLine(keys.Dequeue));
        Assert.Single(keys);

        static ConsoleKeyInfo Key(char character, ConsoleKey key) => new(character, key, shift: false, alt: false, control: false);
    }

    private static async Task<(int ExitCode, string Output)> RunAsync(
        IServiceProvider services, string email, params string[] passwords)
    {
        using var input = new StringReader($"{email}\n");
        using var output = new StringWriter();
        var exitCode = await ChangePasswordCommand.RunAsync(services, input, new Queue<string>(passwords).Dequeue, output);
        return (exitCode, output.ToString());
    }

    private static async Task AssertNothingChangedAsync(TestBroker broker, HttpClient openSession)
    {
        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(openSession));
        Assert.Equal(HttpStatusCode.OK, await LoginAsync(openSession, broker));
        await using var context = TestDatabase.CreateContext();
        Assert.False(await context.AuditEntries.AnyAsync(
            entry => entry.BrokerId == broker.Id && entry.Action == AuditAction.PasswordChanged, CancellationToken));
    }

    private static async Task<HttpStatusCode> GetSessionStatusAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/auth/me", CancellationToken);
        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> LoginAsync(HttpClient client, TestBroker broker)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/auth/login", new { broker.Email, broker.Password }, CancellationToken);
        return response.StatusCode;
    }

    private static async Task WaitUntilBlockedAsync(CrimoDbContext holder)
    {
        var holderId = ((NpgsqlConnection)holder.Database.GetDbConnection()).ProcessID;
        await using var context = TestDatabase.CreateContext();

        for (var attempt = 0; attempt < 300; attempt++)
        {
            if (await context.Database
                .SqlQuery<bool>($"SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE {holderId} = ANY (pg_blocking_pids(pid))) AS \"Value\"")
                .SingleAsync(CancellationToken))
            {
                return;
            }

            await Task.Delay(100, CancellationToken);
        }

        Assert.Fail("A troca não esperou pela trava.");
    }

    /// <summary>Falha como o banco falharia, depois que a senha antiga já saiu.</summary>
    private sealed class FailingPasswordHasher : PasswordHasher<Broker>
    {
        public override string HashPassword(Broker user, string password) => throw new NpgsqlException("Falha simulada.");
    }

    private sealed class PausingPasswordHasher : PasswordHasher<Broker>
    {
        public TaskCompletionSource Checked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ManualResetEventSlim Continue { get; } = new();

        public override PasswordVerificationResult VerifyHashedPassword(Broker user, string hashedPassword, string providedPassword)
        {
            var result = base.VerifyHashedPassword(user, hashedPassword, providedPassword);
            Checked.TrySetResult();
            Continue.Wait(TimeSpan.FromSeconds(30));
            return result;
        }
    }
}
