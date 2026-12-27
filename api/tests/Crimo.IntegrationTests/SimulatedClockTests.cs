using System.Net;
using System.Net.Http.Json;
using Crimo.Api.Simulation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Crimo.IntegrationTests;

public class SimulatedClockTests(CrimoApiFactory factory) : IClassFixture<CrimoApiFactory>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("Development", null)]
    [InlineData("Development", "false")]
    [InlineData("Production", "true")]
    public async Task Nobody_changes_the_clock_unless_development_allows_it(string environment, string? isAllowed)
    {
        await using var api = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            if (isAllowed is not null)
            {
                builder.UseSetting(SimulatedClock.Setting, isAllowed);
            }
        });
        using var client = api.CreateClient();

        using var response = await ChangeAsync(client, DateTimeOffset.UtcNow.AddMonths(2));

        Assert.False(response.IsSuccessStatusCode);
        Assert.Same(TimeProvider.System, api.Services.GetRequiredService<TimeProvider>());
    }

    [Fact]
    public async Task When_allowed_the_clock_goes_forward_and_never_back()
    {
        await using var api = factory.WithWebHostBuilder(builder => builder
            .UseEnvironment("Development").UseSetting(SimulatedClock.Setting, "true"));
        using var client = api.CreateClient();
        var future = DateTimeOffset.UtcNow.AddMonths(2);

        using var forward = await ChangeAsync(client, future);
        using var back = await ChangeAsync(client, future.AddDays(-1));

        Assert.Equal(HttpStatusCode.NoContent, forward.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, back.StatusCode);
        var now = api.Services.GetRequiredService<TimeProvider>().GetUtcNow();
        Assert.InRange(now, future, future.AddMinutes(1));
    }

    private static Task<HttpResponseMessage> ChangeAsync(HttpClient client, DateTimeOffset now) =>
        client.PutAsJsonAsync(ClockEndpoints.Route, new { now }, CancellationToken);
}
