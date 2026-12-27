using System.Net;
using System.Net.Http.Json;
using System.Text;
using Crimo.Api.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Crimo.IntegrationTests.Auth;

public class LoginTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_opens_a_session_with_a_protected_cookie()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = factory.CreateClient();

        using var response = await PostLoginAsync(client, broker.Email, broker.Password);
        var session = await client.GetFromJsonAsync<SessionResponse>("/api/auth/me", CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(broker.Id, session!.BrokerId);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), value => value.StartsWith("crimo_session="));
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=strict", cookie);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_get_the_same_answer()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = factory.CreateClient();

        using var wrongPassword = await PostLoginAsync(client, broker.Email, "outra senha 123");
        using var unknownEmail = await PostLoginAsync(client, "ninguem@exemplo.test", "outra senha 123");

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(await ReadTitleAsync(wrongPassword), await ReadTitleAsync(unknownEmail));
    }

    [Fact]
    public async Task Fifth_wrong_password_blocks_even_the_right_one()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = factory.CreateClient();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var wrong = await PostLoginAsync(client, broker.Email, "outra senha 123");
        }

        using var response = await PostLoginAsync(client, broker.Email, broker.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Too_many_attempts_in_a_minute_are_refused()
    {
        await using var limitedFactory = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("Auth:LoginAttemptsPerMinute", "1"));
        using var client = limitedFactory.CreateClient();

        using var first = await PostLoginAsync(client, "ninguem@exemplo.test", "outra senha 123");
        using var second = await PostLoginAsync(client, "ninguem@exemplo.test", "outra senha 123");

        Assert.Equal(HttpStatusCode.Unauthorized, first.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        var problem = await second.Content.ReadFromJsonAsync<ProblemDetails>(CancellationToken);
        Assert.Equal("Muitas tentativas. Espere um minuto e tente de novo.", problem!.Title);
        Assert.False(string.IsNullOrEmpty(problem.Type));
    }

    [Fact]
    public async Task Login_without_password_explains_the_missing_field()
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/auth/login", new { Email = "a@exemplo.test" }, CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(CancellationToken);
        Assert.Equal("Confira os dados enviados.", problem!.Title);
        Assert.Equal(["Informe a senha."], problem.Errors["password"]);
    }

    [Theory]
    [InlineData("a\u0000@exemplo.test")]
    [InlineData("a\uFFFE@exemplo.test")]
    [InlineData("joão@exemplo.test")]
    public async Task Email_with_an_unsupported_character_is_refused(string email)
    {
        using var client = factory.CreateClient();

        using var response = await PostLoginAsync(client, email, "outra senha 123");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Malformed_request_is_the_callers_error()
    {
        using var client = factory.CreateClient();
        using var content = new StringContent("isto não é JSON", Encoding.UTF8, "application/json");

        using var response = await client.PostAsync("/api/auth/login", content, CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Logout_requires_the_csrf_token_and_ends_the_session()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = factory.CreateClient();
        var session = await broker.LoginAsync(client);

        using var withoutToken = await client.PostAsync("/api/auth/logout", content: null, CancellationToken);
        using var stillLoggedIn = await client.GetAsync("/api/auth/me", CancellationToken);

        client.DefaultRequestHeaders.Add(CsrfMiddleware.HeaderName, session.CsrfToken);
        using var withToken = await client.PostAsync("/api/auth/logout", content: null, CancellationToken);
        using var afterLogout = await client.GetAsync("/api/auth/me", CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, withoutToken.StatusCode);
        Assert.Equal(HttpStatusCode.OK, stillLoggedIn.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, withToken.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);
    }

    private static Task<HttpResponseMessage> PostLoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password }, CancellationToken);

    private static async Task<string?> ReadTitleAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ProblemDetails>(CancellationToken))!.Title;
}
