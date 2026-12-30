using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Json;
using Crimo.Api.Auth;
using Crimo.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Crimo.IntegrationTests.Auth;

public class PasswordHashStrengthTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private const int OldIterations = 100_000;
    private const int CurrentIterations = 220_000;
    private const string NewPassword = "outra senha fictícia 456";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Passwords_set_in_the_terminal_use_the_current_strength()
    {
        var email = $"{Guid.NewGuid():N}@exemplo.test";
        using var input = new StringReader($"Corretor Exemplo\n{email}\nsenha ficticia 123\n");

        Assert.Equal(0, await CreateBrokerCommand.RunAsync(factory.Services, input, TextWriter.Null));
        var created = await ReadIterationsAsync(email);
        await SaveOldHashAsync(email, "senha ficticia 123");
        Assert.Equal(0, await ChangePasswordAsync(email));

        Assert.Equal(CurrentIterations, created);
        Assert.Equal(CurrentIterations, await ReadIterationsAsync(email));
    }

    [Fact]
    public async Task First_login_replaces_an_old_hash_and_ends_the_other_sessions_only_once()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var openBefore = await broker.OpenSessionAsync(factory.CreateClient());
        await SaveOldHashAsync(broker.Email, broker.Password);
        using var first = factory.CreateClient();
        using var second = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, await LoginAsync(first, broker));

        Assert.Equal(CurrentIterations, await ReadIterationsAsync(broker.Email));
        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(first));
        Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(openBefore));

        Assert.Equal(HttpStatusCode.OK, await LoginAsync(second, broker));
        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(first));
        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(second));
    }

    /// <summary>A regra contra senha previsível vale só para senha nova: quem já tem uma não pode ficar de fora.</summary>
    [Theory]
    [InlineData("123456789012")]
    [InlineData("curta")]
    public async Task Password_that_would_be_refused_today_still_logs_in_and_gets_the_new_hash(string password)
    {
        var broker = await TestBroker.CreateAsync(factory.Services) with { Password = password };
        await SaveOldHashAsync(broker.Email, broker.Password);
        using var first = factory.CreateClient();
        using var second = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, await LoginAsync(first, broker));

        Assert.Equal(CurrentIterations, await ReadIterationsAsync(broker.Email));
        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(first));
        Assert.Equal(HttpStatusCode.OK, await LoginAsync(second, broker));
    }

    [Fact]
    public async Task Wrong_password_keeps_the_old_hash_and_the_right_one_still_opens()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        await SaveOldHashAsync(broker.Email, broker.Password);
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, broker with { Password = NewPassword }));
        Assert.Equal(OldIterations, await ReadIterationsAsync(broker.Email));

        Assert.Equal(HttpStatusCode.OK, await LoginAsync(client, broker));
        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(client));
    }

    [Fact]
    public async Task Two_first_logins_at_the_same_time_both_open_a_valid_session()
    {
        using var bothChecked = new Barrier(2);
        await using var paused = PauseAfterFirstChecks(2, () => bothChecked.SignalAndWait(TimeSpan.FromSeconds(30)));
        var broker = await TestBroker.CreateAsync(factory.Services);
        await SaveOldHashAsync(broker.Email, broker.Password);
        using var phone = paused.CreateClient();
        using var computer = paused.CreateClient();

        var statuses = await Task.WhenAll(
            Task.Run(() => LoginAsync(phone, broker), CancellationToken),
            Task.Run(() => LoginAsync(computer, broker), CancellationToken));

        Assert.All(statuses, status => Assert.Equal(HttpStatusCode.OK, status));
        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(phone));
        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(computer));
        Assert.Equal(CurrentIterations, await ReadIterationsAsync(broker.Email));
    }

    [Fact]
    public async Task Replacing_the_hash_does_not_undo_a_password_change_made_meanwhile()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        await SaveOldHashAsync(broker.Email, broker.Password);
        await using var paused = PauseAfterFirstChecks(
            1, () => Assert.Equal(0, ChangePasswordAsync(broker.Email).GetAwaiter().GetResult()));
        using var client = paused.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, broker));

        Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(client));
        Assert.Equal(HttpStatusCode.OK, await LoginAsync(client, broker with { Password = NewPassword }));
    }

    /// <summary>O Identity não grava um corretor com cadastro inválido, então o hash antigo fica; a entrada não pode depender da troca.</summary>
    [Fact]
    public async Task Broker_that_Identity_refuses_to_save_still_logs_in()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        await SaveOldHashAsync(broker.Email, broker.Password);
        await using var context = TestDatabase.CreateContext();
        var saved = context.Users.Where(user => user.Id == broker.Id);
        await saved.ExecuteUpdateAsync(user => user.SetProperty(item => item.UserName, "nome com espaço"), CancellationToken);
        using var client = factory.CreateClient();

        try
        {
            var status = await LoginAsync(client, broker).WaitAsync(TimeSpan.FromSeconds(30), CancellationToken);

            Assert.Equal(HttpStatusCode.OK, status);
            Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(client));
            Assert.Equal(OldIterations, await ReadIterationsAsync(broker.Email));
        }
        finally
        {
            await saved.ExecuteDeleteAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Block_saved_while_the_hash_is_replaced_refuses_the_login_and_stays()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        await SaveOldHashAsync(broker.Email, broker.Password);
        await using var paused = PauseAfterFirstChecks(1, () => BlockAsync(broker.Email).GetAwaiter().GetResult());
        using var client = paused.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, broker));

        Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(client));
        await using var context = TestDatabase.CreateContext();
        var saved = await context.Users.SingleAsync(user => user.Id == broker.Id, CancellationToken);
        Assert.True(saved.LockoutEnd > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Broker_deleted_while_the_hash_is_replaced_is_refused()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        await SaveOldHashAsync(broker.Email, broker.Password);
        await using var paused = PauseAfterFirstChecks(1, () =>
        {
            using var context = TestDatabase.CreateContext();
            Assert.Equal(1, context.Users.Where(user => user.Id == broker.Id).ExecuteDelete());
        });
        using var client = paused.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, broker));
    }

    private WebApplicationFactory<Program> PauseAfterFirstChecks(int checks, Action pause) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IPasswordHasher<Broker>>(provider => new PausingPasswordHasher(
                provider.GetRequiredService<IOptions<PasswordHasherOptions>>(), checks, pause))));

    private async Task BlockAsync(string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Broker>>();
        var result = await users.SetLockoutEndDateAsync(
            (await users.FindByEmailAsync(email))!, DateTimeOffset.UtcNow.AddMinutes(15));
        Assert.True(result.Succeeded);
    }

    private static async Task SaveOldHashAsync(string email, string password)
    {
        var hasher = new PasswordHasher<Broker>(Options.Create(new PasswordHasherOptions { IterationCount = OldIterations }));
        await using var context = TestDatabase.CreateContext();
        var broker = await context.Users.SingleAsync(user => user.Email == email, CancellationToken);
        broker.PasswordHash = hasher.HashPassword(broker, password);
        await context.SaveChangesAsync(CancellationToken);
    }

    /// <summary>No formato do Identity, as repetições ficam em 4 bytes, depois da versão (1 byte) e do algoritmo (4 bytes).</summary>
    private static async Task<int> ReadIterationsAsync(string email)
    {
        await using var context = TestDatabase.CreateContext();
        var hash = await context.Users
            .Where(user => user.Email == email)
            .Select(user => user.PasswordHash)
            .SingleAsync(CancellationToken);
        return BinaryPrimitives.ReadInt32BigEndian(Convert.FromBase64String(hash!).AsSpan(5));
    }

    private async Task<int> ChangePasswordAsync(string email)
    {
        using var input = new StringReader($"{email}\n");
        return await ChangePasswordCommand.RunAsync(factory.Services, input, () => NewPassword, TextWriter.Null);
    }

    private static async Task<HttpStatusCode> LoginAsync(HttpClient client, TestBroker broker)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/auth/login", new { broker.Email, broker.Password }, CancellationToken);
        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> GetSessionStatusAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/auth/me", CancellationToken);
        return response.StatusCode;
    }

    private sealed class PausingPasswordHasher(IOptions<PasswordHasherOptions> options, int checks, Action pause)
        : PasswordHasher<Broker>(options)
    {
        private int _checks;

        public override PasswordVerificationResult VerifyHashedPassword(Broker user, string hashedPassword, string providedPassword)
        {
            var result = base.VerifyHashedPassword(user, hashedPassword, providedPassword);

            if (Interlocked.Increment(ref _checks) <= checks)
            {
                pause();
            }

            return result;
        }
    }
}
