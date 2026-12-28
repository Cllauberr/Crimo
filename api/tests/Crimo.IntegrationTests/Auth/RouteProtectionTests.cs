using System.Net;
using Crimo.Api.Auth;
using Crimo.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Crimo.IntegrationTests.Auth;

public class RouteProtectionTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private static readonly string[] PublicRoutes = ["/health", "/api/auth/login", "/webhooks/whatsapp/"];

    [Fact]
    public async Task Every_route_requires_login_except_the_public_ones()
    {
        using var client = factory.CreateClient();

        await AssertEveryProtectedRouteRefusesAsync(client, "sem login");
    }

    [Fact]
    public async Task Every_protected_route_refuses_a_revoked_session()
    {
        var broker = await TestBroker.CreateAsync(factory.Services);
        using var client = await broker.OpenSessionAsync(factory.CreateClient());

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<Broker>>();
            await users.UpdateSecurityStampAsync((await users.FindByEmailAsync(broker.Email))!);
        }

        await AssertEveryProtectedRouteRefusesAsync(client, "com a sessão encerrada");
    }

    [Fact]
    public void Only_health_and_logout_are_exceptions_to_the_session_check()
    {
        Assert.Equal(["/health"], RoutesWith<IgnoresSession>());
        Assert.Equal(["/api/auth/logout"], RoutesWith<AcceptsSessionWithoutDatabase>());

        IEnumerable<string?> RoutesWith<TMetadata>() where TMetadata : class => factory.Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<TMetadata>() is not null)
            .Select(endpoint => (endpoint as RouteEndpoint)?.RoutePattern.RawText);
    }

    private async Task AssertEveryProtectedRouteRefusesAsync(HttpClient client, string situation)
    {
        var protectedRoutes = factory.Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Where(route => !PublicRoutes.Contains(route.RoutePattern.RawText))
            .ToList();

        Assert.NotEmpty(protectedRoutes);

        foreach (var route in protectedRoutes)
        {
            var path = "/" + string.Join('/', route.RoutePattern.PathSegments.Select(segment =>
                segment.Parts is [RoutePatternLiteralPart literal] ? literal.Content : Guid.NewGuid().ToString()));
            var methods = route.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"];

            foreach (var method in methods)
            {
                using var request = new HttpRequestMessage(new HttpMethod(method), path);
                using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

                Assert.True(
                    response.StatusCode == HttpStatusCode.Unauthorized,
                    $"{method} {path} respondeu {(int)response.StatusCode} {situation}.");
            }
        }
    }
}
