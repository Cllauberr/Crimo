using System.Net;
using System.Net.Http.Json;
using Crimo.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Crimo.IntegrationTests.Auth;

public class SessionSecurityTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Revoked_session_is_refused_and_the_broker_can_log_in_again()
    {
        await using var strictFactory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero)));
        var broker = await TestBroker.CreateAsync(strictFactory.Services);
        using var client = strictFactory.CreateClient();
        await broker.LoginAsync(client);

        await using (var scope = strictFactory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<Broker>>();
            await users.UpdateSecurityStampAsync((await users.FindByEmailAsync(broker.Email))!);
        }

        using var revoked = await client.GetAsync("/api/auth/me", CancellationToken);
        await broker.LoginAsync(client);
        using var renewed = await client.GetAsync("/api/auth/me", CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
    }

    [Fact]
    public async Task Every_refused_login_costs_one_password_calculation()
    {
        var hasher = new CountingPasswordHasher();
        await using var countingFactory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IPasswordHasher<Broker>>(hasher)));
        var broker = await TestBroker.CreateAsync(countingFactory.Services);
        using var client = countingFactory.CreateClient();

        for (var attempt = 1; attempt <= 7; attempt++)
        {
            Assert.Equal(1, await CountCalculationsAsync(broker.Email));
        }

        Assert.Equal(1, await CountCalculationsAsync("ninguem@exemplo.test"));

        async Task<int> CountCalculationsAsync(string email)
        {
            var before = hasher.Calculations;
            using var response = await client.PostAsJsonAsync(
                "/api/auth/login", new { email, password = "outra senha 123" }, CancellationToken);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            return hasher.Calculations - before;
        }
    }

    [Fact]
    public async Task Outside_development_the_cookies_require_https()
    {
        await using var productionFactory = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        var broker = await TestBroker.CreateAsync(productionFactory.Services);
        using var client = productionFactory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
        });

        using var response = await client.PostAsJsonAsync(
            "/api/auth/login", new { broker.Email, broker.Password }, CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.All(response.Headers.GetValues("Set-Cookie"), cookie => Assert.Contains("; secure", cookie));
    }

    private sealed class CountingPasswordHasher : PasswordHasher<Broker>
    {
        public int Calculations { get; private set; }

        public override string HashPassword(Broker user, string password)
        {
            Calculations++;
            return base.HashPassword(user, password);
        }

        public override PasswordVerificationResult VerifyHashedPassword(Broker user, string hashedPassword, string providedPassword)
        {
            Calculations++;
            return base.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }
}
