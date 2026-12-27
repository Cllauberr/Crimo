using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Crimo.IntegrationTests;

public class CrimoApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Crimo", TestDatabase.ConnectionString);
        // Todos os testes saem do mesmo endereço; o limite real tem um teste próprio.
        builder.UseSetting("Auth:LoginAttemptsPerMinute", "1000");
    }
}
