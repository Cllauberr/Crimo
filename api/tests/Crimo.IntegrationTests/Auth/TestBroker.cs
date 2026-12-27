using System.Net.Http.Json;
using Crimo.Api.Auth;
using Crimo.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Crimo.IntegrationTests.Auth;

public sealed record TestBroker(Guid Id, string Email, string Password)
{
    public static async Task<TestBroker> CreateAsync(IServiceProvider services)
    {
        const string password = "senha ficticia 123";
        var email = $"{Guid.NewGuid():N}@exemplo.test";

        await using var scope = services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Broker>>();
        var broker = new Broker { Name = "Corretor Exemplo", Email = email, UserName = email };
        var result = await users.CreateAsync(broker, password);

        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(error => error.Description)));

        return new TestBroker(broker.Id, email, password);
    }

    public async Task<SessionResponse> LoginAsync(HttpClient client)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { Email, Password }, cancellationToken);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<SessionResponse>(cancellationToken))!;
    }
}
