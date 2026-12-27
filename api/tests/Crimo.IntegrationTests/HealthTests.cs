using System.Net;
using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace Crimo.IntegrationTests;

public class HealthTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    [Fact]
    public async Task Health_returns_ok_when_the_database_is_available()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health", cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(cancellationToken));
    }

    [Fact]
    public async Task Health_returns_service_unavailable_when_the_database_is_down()
    {
        const string unreachableDatabase = "Host=localhost;Port=1;Database=crimo_test;Username=none;Timeout=2";
        await using var offlineFactory = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Crimo", unreachableDatabase));
        using var client = offlineFactory.CreateClient();

        using var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }
}
