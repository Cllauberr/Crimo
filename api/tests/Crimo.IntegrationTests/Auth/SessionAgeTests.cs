using System.Globalization;
using System.Net;
using Crimo.Api.Auth;
using Crimo.Api.Simulation;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Crimo.IntegrationTests.Auth;

public class SessionAgeTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private const string SessionCookie = "crimo_session";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Daily_use_keeps_the_session_only_until_30_days_after_login()
    {
        var clock = new SimulatedClock();
        await using var api = CreateWithClock(clock);
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = await broker.OpenSessionAsync(api.CreateClient());
        var login = clock.GetUtcNow();

        for (var day = 1; day < 30; day++)
        {
            Assert.True(clock.TryAdvanceTo(login.AddDays(day)));
            Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(client));
        }

        Assert.True(clock.TryAdvanceTo(login.AddDays(30).AddMinutes(-1)));
        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(client));

        Assert.True(clock.TryAdvanceTo(login.AddDays(30)));
        Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(client));

        await broker.LoginAsync(client);
        Assert.Equal(HttpStatusCode.OK, await GetSessionStatusAsync(client));
    }

    [Fact]
    public async Task Session_without_use_still_ends_after_7_days()
    {
        var clock = new SimulatedClock();
        await using var api = CreateWithClock(clock);
        using var client = await TestBroker.OpenSessionAsync(api);

        Assert.True(clock.TryAdvanceTo(clock.GetUtcNow().AddDays(7)));

        Assert.Equal(HttpStatusCode.Unauthorized, await GetSessionStatusAsync(client));
    }

    /// <summary>Os cookies de antes do limite não têm o instante da entrada, e um relógio adiantado grava um no futuro.</summary>
    [Fact]
    public async Task Cookie_is_accepted_only_with_a_login_time_that_makes_sense()
    {
        var now = DateTimeOffset.UtcNow;
        var cookies = new CookieContainer();
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = factory.CreateDefaultClient(new CookieContainerHandler(cookies));
        await broker.LoginAsync(client);
        var format = factory.Services
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme)
            .TicketDataFormat;
        var cookie = cookies.GetCookies(factory.Server.BaseAddress)[SessionCookie]!;
        var ticket = format.Unprotect(cookie.Value)!;

        Assert.Equal(HttpStatusCode.OK, await GetStatusWithLoginTimeAsync(ToSeconds(now)));
        Assert.Equal(HttpStatusCode.OK, await GetStatusWithLoginTimeAsync(ToSeconds(now.AddMinutes(4))));

        string?[] refused =
        [
            null,
            "ontem",
            ToSeconds(now.AddMinutes(10)),
            ToSeconds(now.AddDays(5)),
            long.MaxValue.ToString(CultureInfo.InvariantCulture),
            long.MinValue.ToString(CultureInfo.InvariantCulture),
        ];

        foreach (var loginTime in refused)
        {
            var status = await GetStatusWithLoginTimeAsync(loginTime);
            Assert.True(status == HttpStatusCode.Unauthorized, $"Entrada em '{loginTime}' respondeu {(int)status}.");
        }

        Task<HttpStatusCode> GetStatusWithLoginTimeAsync(string? loginTime)
        {
            ticket.Properties.SetString(AuthSetup.LoginTimeKey, loginTime);
            cookie.Value = format.Protect(ticket);
            return GetSessionStatusAsync(client);
        }

        static string ToSeconds(DateTimeOffset moment) =>
            moment.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
    }

    private WebApplicationFactory<Program> CreateWithClock(TimeProvider clock) =>
        factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton(clock)));

    private static async Task<HttpStatusCode> GetSessionStatusAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/auth/me", CancellationToken);
        return response.StatusCode;
    }
}
