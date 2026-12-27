using Crimo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Xunit;

[assembly: AssemblyFixture(typeof(Crimo.IntegrationTests.TestDatabase))]

namespace Crimo.IntegrationTests;

public class TestDatabase : IAsyncLifetime
{
    public static string ConnectionString { get; } = LoadConnectionString();

    public async ValueTask InitializeAsync()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public static CrimoDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<CrimoDbContext>()
            .UseNpgsql(ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options);

    public static void EnsureIsTestDatabase(string connectionString)
    {
        var database = new NpgsqlConnectionStringBuilder(connectionString).Database;

        if (database is null || !database.EndsWith("_test", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Os testes só rodam em banco com nome terminado em _test, e não em '{database}'.");
        }
    }

    private static string LoadConnectionString()
    {
        var connectionString = new ConfigurationBuilder()
            .AddUserSecrets<TestDatabase>(optional: true)
            .AddEnvironmentVariables()
            .Build()
            .GetConnectionString("CrimoTest")
            ?? throw new InvalidOperationException("Configure ConnectionStrings:CrimoTest com dotnet user-secrets. Veja o README.");

        EnsureIsTestDatabase(connectionString);

        return connectionString;
    }
}
