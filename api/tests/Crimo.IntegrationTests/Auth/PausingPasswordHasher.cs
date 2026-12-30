using Crimo.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Crimo.IntegrationTests.Auth;

/// <summary>Para o pedido logo depois de conferir a senha, para outra gravação chegar antes da dele.</summary>
internal sealed class PausingPasswordHasher(IOptions<PasswordHasherOptions> options, int checks, Action pause)
    : PasswordHasher<Broker>(options)
{
    private int _checks;

    public static WebApplicationFactory<Program> PauseAfterFirstChecks(CrimoApiFactory factory, int checks, Action pause) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IPasswordHasher<Broker>>(provider => new PausingPasswordHasher(
                provider.GetRequiredService<IOptions<PasswordHasherOptions>>(), checks, pause))));

    public override PasswordVerificationResult VerifyHashedPassword(Broker user, string hashedPassword, string providedPassword)
    {
        var result = base.VerifyHashedPassword(user, hashedPassword, providedPassword);

        if (Interlocked.Increment(ref _checks) <= checks)
        {
            pause();
        }

        return result;
    }
}
