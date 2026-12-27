using Crimo.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Xunit;

namespace Crimo.IntegrationTests;

public class SimulatorGuardTests
{
    /// <summary>
    /// Inicia só o primeiro serviço, sem subir a API: com ela, o teste dependia de qual erro aparecia primeiro,
    /// o da trava ou o do servidor já encerrado.
    /// </summary>
    [Theory]
    [InlineData("Development", true)]
    [InlineData("Staging", false)]
    [InlineData("Production", false)]
    public async Task With_simulators_the_API_only_starts_in_development(string environment, bool isAllowed)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new("ConnectionStrings:Crimo", TestDatabase.ConnectionString)])
            .Build();
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(TimeProvider.System)
            .AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = environment })
            .AddInfrastructure(configuration)
            .BuildServiceProvider();

        // Tem de ser o primeiro: depois dele, a fila já estaria fazendo de conta que envia.
        var first = services.GetServices<IHostedService>().First();
        var error = await Record.ExceptionAsync(() => first.StartAsync(TestContext.Current.CancellationToken));

        Assert.Equal(isAllowed, error is null);
        Assert.Equal("SimulatorGuard", first.GetType().Name);
    }
}
