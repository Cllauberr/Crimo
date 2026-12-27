using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Crimo.IntegrationTests;

public class CrimoApiFactory : WebApplicationFactory<Program>
{
    public const string WhatsAppSecret = "segredo ficticio do aplicativo";
    public const string WhatsAppVerifyToken = "codigo ficticio de verificacao";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Crimo", TestDatabase.ConnectionString);
        // Todos os testes saem do mesmo endereço; o limite real tem um teste próprio.
        builder.UseSetting("Auth:LoginAttemptsPerMinute", "1000");
        builder.UseSetting("Jobs:RunInBackground", "false");
        builder.UseSetting("WhatsApp:AppSecret", WhatsAppSecret);
        builder.UseSetting("WhatsApp:VerifyToken", WhatsAppVerifyToken);
    }
}
