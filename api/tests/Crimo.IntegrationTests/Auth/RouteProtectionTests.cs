using System.Net;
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
                    $"{method} {path} respondeu {(int)response.StatusCode} sem login.");
            }
        }
    }
}
