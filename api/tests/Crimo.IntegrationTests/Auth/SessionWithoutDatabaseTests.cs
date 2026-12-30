using System.Data.Common;
using System.Net;
using Crimo.Api.Auth;
using Crimo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Crimo.IntegrationTests.Auth;

/// <summary>Uma sessão aberta com o banco no ar, usada depois que ele caiu.</summary>
public class SessionWithoutDatabaseTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private const string UnreachableDatabase = "Host=127.0.0.1;Port=1;Database=crimo_test;Username=none;Timeout=2";

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Health_answers_the_same_with_and_without_a_session()
    {
        await using var offline = CreateOffline();
        using var anonymous = offline.CreateClient();
        using var loggedIn = await OpenSessionAsync(offline);

        using var expected = await anonymous.GetAsync("/health", CancellationToken);
        using var response = await loggedIn.GetAsync("/health", CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, expected.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync(CancellationToken));
    }

    /// <summary>Depois da metade dos 7 dias, a resposta também tentaria renovar o cookie.</summary>
    [Theory]
    [InlineData(true, 0)]
    [InlineData(true, 4)]
    [InlineData(false, 0)]
    [InlineData(false, 4)]
    public async Task Logout_erases_the_cookie_with_or_without_the_database(bool isDatabaseDown, int daysAfterLogin)
    {
        await using var later = Create(isDatabaseDown, daysAfterLogin);
        using var client = await OpenSessionAsync(later);

        using var response = await client.PostAsync("/api/auth/logout", content: null, CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var cookie = Assert.Single(SessionCookies(response));
        Assert.StartsWith("crimo_session=;", cookie);
        Assert.Contains("expires=Thu, 01 Jan 1970", cookie);
    }

    /// <summary>Mostra que o teste acima passa mesmo pela hora de renovar.</summary>
    [Fact]
    public async Task Cookie_is_renewed_by_use_after_half_of_its_life()
    {
        await using var later = Create(isDatabaseDown: false, daysAfterLogin: 4);
        using var client = await OpenSessionAsync(later);

        using var response = await client.GetAsync("/api/auth/me", CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("crimo_session=;", Assert.Single(SessionCookies(response)));
    }

    [Fact]
    public async Task Logout_still_requires_a_session_and_the_csrf_token()
    {
        await using var offline = CreateOffline();
        using var anonymous = offline.CreateClient();
        using var withoutToken = await OpenSessionAsync(offline);
        withoutToken.DefaultRequestHeaders.Remove(CsrfMiddleware.HeaderName);

        using var noSession = await anonymous.PostAsync("/api/auth/logout", content: null, CancellationToken);
        using var noToken = await withoutToken.PostAsync("/api/auth/logout", content: null, CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, noSession.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        Assert.Empty(SessionCookies(noToken));
    }

    /// <summary>O código anti-CSRF não usa o banco: responder 400 mostraria que a sessão foi aceita sem conferência.</summary>
    [Theory]
    [InlineData("GET", "/api/auth/me")]
    [InlineData("POST", "/api/contacts")]
    [InlineData("GET", "/api/rota-que-nao-existe")]
    public async Task Other_routes_do_not_accept_an_unchecked_session(string method, string path)
    {
        await using var offline = CreateOffline();
        using var client = await OpenSessionAsync(offline);
        client.DefaultRequestHeaders.Remove(CsrfMiddleware.HeaderName);
        using var request = new HttpRequestMessage(new HttpMethod(method), path);

        using var response = await client.SendAsync(request, CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    /// <summary>O banco falha na conferência da sessão e volta antes da troca do carimbo.</summary>
    [Theory]
    [InlineData(true, HttpStatusCode.OK)]
    [InlineData(false, HttpStatusCode.Unauthorized)]
    public async Task Database_back_during_logout_ends_the_sessions_only_for_a_session_still_valid(
        bool isAlreadyEnded, HttpStatusCode currentSession)
    {
        await using var unstable = CreateFailing(new UncheckedSession());
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var leaving = await OpenSessionAsync(unstable, broker);

        if (isAlreadyEnded)
        {
            using var before = await broker.OpenSessionAsync(factory.CreateClient());
            using var ended = await before.PostAsync("/api/auth/logout", content: null, CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, ended.StatusCode);
        }

        using var current = await broker.OpenSessionAsync(factory.CreateClient());

        using var response = await leaving.PostAsync("/api/auth/logout", content: null, CancellationToken);
        using var afterLogout = await current.GetAsync("/api/auth/me", CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(currentSession, afterLogout.StatusCode);
    }

    [Fact]
    public async Task Database_lost_after_the_check_still_erases_the_cookie()
    {
        await using var unstable = CreateFailing(new FailingWrite());
        using var client = await OpenSessionAsync(unstable);

        using var response = await client.PostAsync("/api/auth/logout", content: null, CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.StartsWith("crimo_session=;", Assert.Single(SessionCookies(response)));
    }

    /// <summary>Só erro de banco deixa sair sem conferir: um defeito nosso não pode passar por saída bem-sucedida.</summary>
    [Fact]
    public async Task Logout_does_not_hide_an_error_that_is_not_from_the_database()
    {
        await using var broken = CreateFailing(new BrokenCheck());
        using var client = await OpenSessionAsync(broken);

        using var response = await client.PostAsync("/api/auth/logout", content: null, CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Empty(SessionCookies(response));
        var body = await response.Content.ReadAsStringAsync(CancellationToken);
        Assert.Contains("Algo deu errado. Tente de novo.", body);
        Assert.DoesNotContain(BrokenCheck.Detail, body);
        Assert.DoesNotContain(nameof(InvalidOperationException), body);
    }

    private WebApplicationFactory<Program> CreateOffline() => Create(isDatabaseDown: true, daysAfterLogin: 0);

    private WebApplicationFactory<Program> Create(bool isDatabaseDown, int daysAfterLogin) =>
        factory.WithWebHostBuilder(builder =>
        {
            if (isDatabaseDown)
            {
                builder.UseSetting("ConnectionStrings:Crimo", UnreachableDatabase);
            }

            builder.ConfigureTestServices(services =>
                services.AddSingleton<TimeProvider>(new LaterClock(TimeSpan.FromDays(daysAfterLogin))));
        });

    private WebApplicationFactory<Program> CreateFailing(DbCommandInterceptor database) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<CrimoDbContext>(options => options.AddInterceptors(database))));

    private async Task<HttpClient> OpenSessionAsync(WebApplicationFactory<Program> target) =>
        await OpenSessionAsync(target, await TestBroker.CreateAsync(factory.Services));

    /// <summary>Entra com o banco no ar e leva o cookie e o código anti-CSRF para a outra API.</summary>
    private async Task<HttpClient> OpenSessionAsync(WebApplicationFactory<Program> target, TestBroker broker)
    {
        var cookies = new CookieContainer();
        using var online = factory.CreateDefaultClient(new CookieContainerHandler(cookies));
        var session = await broker.LoginAsync(online);

        var client = target.CreateDefaultClient(new CookieContainerHandler(cookies));
        client.DefaultRequestHeaders.Add(CsrfMiddleware.HeaderName, session.CsrfToken);
        return client;
    }

    private static List<string> SessionCookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? [.. cookies.Where(cookie => cookie.StartsWith("crimo_session=", StringComparison.Ordinal))]
            : [];

    private sealed class LaterClock(TimeSpan delay) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + delay;
    }

    private sealed class UncheckedSession : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default) =>
            throw new NpgsqlException("falha simulada");
    }

    private sealed class FailingWrite : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            throw new NpgsqlException("falha simulada");
    }

    private sealed class BrokenCheck : DbCommandInterceptor
    {
        public const string Detail = "detalhe ficticio do defeito";

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException(Detail);
    }
}
