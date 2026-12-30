using Crimo.Domain.Audit;
using Crimo.Infrastructure.Identity;
using Crimo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Api.Auth;

/// <summary>Confere e-mail e senha na entrada, conta os erros e deixa o resultado no histórico.</summary>
public partial class PasswordCheck(
    UserManager<Broker> users,
    SignInManager<Broker> signIn,
    CrimoDbContext database,
    IPasswordHasher<Broker> passwordHasher,
    TimeProvider clock,
    ILogger<PasswordCheck> logger)
{
    /// <summary>Uma por senha errada que pode atrapalhar a gravação antes do bloqueio, e mais uma.</summary>
    private const int MaxAttempts = 6;

    /// <returns>O corretor, ou <c>null</c> se a entrada foi recusada.</returns>
    public async Task<Broker?> FindBrokerAsync(string email, string password)
    {
        var broker = await users.FindByEmailAsync(email);

        if (broker is null)
        {
            SpendPasswordCheckTime(password);
            LogUnknownEmail(logger);
            return null;
        }

        if (!await CheckAsync(broker, password))
        {
            return null;
        }

        // Se o registro falhar, a entrada também falha: ninguém entra sem deixar rastro.
        await SaveRecordAsync(broker, AuditAction.LoggedIn);
        return broker;
    }

    /// <summary>
    /// Na entrada certa, o Identity zera os erros e troca o hash antigo e o carimbo de segurança, mas não avisa quando não
    /// consegue salvar. O corretor é relido para a sessão nascer com o carimbo do banco. Se outra gravação chegou antes, ela
    /// pode ter trocado a senha ou bloqueado o acesso, e a senha é conferida de novo; se o Identity recusou o cadastro, o
    /// hash antigo fica.
    /// </summary>
    private async Task<bool> CheckAsync(Broker broker, string password)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var previousHash = broker.PasswordHash;
            var previousVersion = broker.ConcurrencyStamp;
            var result = await signIn.CheckPasswordSignInAsync(broker, password, lockoutOnFailure: false);

            if (result.IsLockedOut)
            {
                // Sem registro: quem insiste em uma conta bloqueada encheria a tabela.
                SpendPasswordCheckTime(password);
                return false;
            }

            var entry = database.Entry(broker);

            if (broker.PasswordHash == previousHash && entry.State == EntityState.Unchanged)
            {
                if (!result.Succeeded)
                {
                    await CountWrongPasswordAsync(broker);
                }

                return result.Succeeded;
            }

            var newStamp = broker.SecurityStamp;
            await entry.ReloadAsync();

            if (entry.State == EntityState.Detached)
            {
                return false;
            }

            if (result.Succeeded && (broker.SecurityStamp == newStamp || broker.ConcurrencyStamp == previousVersion))
            {
                return true;
            }

            if (broker.ConcurrencyStamp == previousVersion)
            {
                break;
            }
        }

        await SaveRecordAsync(broker, AuditAction.LoginRefused);
        return false;
    }

    /// <summary>
    /// O registro vai na mesma gravação do contador: a resposta não demora mais por causa dele, e um não fica sem o outro.
    /// O Identity desiste quando outra gravação chega antes, e senhas erradas enviadas juntas contariam como uma só. Só a
    /// contagem é repetida, porque repetir a conferência revelaria, pelo tempo, que o e-mail tem cadastro.
    /// </summary>
    private async Task CountWrongPasswordAsync(Broker broker)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var reachesLimit = broker.AccessFailedCount + 1 >= users.Options.Lockout.MaxFailedAccessAttempts;
            var record = AccessRecord.Create(
                broker.Id, reachesLimit ? AuditAction.LoginBlocked : AuditAction.LoginRefused, clock);
            database.AuditEntries.Add(record);

            if ((await users.AccessFailedAsync(broker)).Succeeded)
            {
                return;
            }

            database.Entry(record).State = EntityState.Detached;
            var entry = database.Entry(broker);
            await entry.ReloadAsync();

            if (entry.State == EntityState.Detached || await users.IsLockedOutAsync(broker))
            {
                return;
            }
        }

        // O erro não pôde ser contado, mas a tentativa não fica sem registro.
        await SaveRecordAsync(broker, AuditAction.LoginRefused);
    }

    private Task SaveRecordAsync(Broker broker, AuditAction action)
    {
        database.AuditEntries.Add(AccessRecord.Create(broker.Id, action, clock));
        return database.SaveChangesAsync();
    }

    /// <summary>
    /// Sem isto, a resposta sairia mais rápida quando o e-mail não existe ou está bloqueado,
    /// e o tempo revelaria quais e-mails têm cadastro.
    /// </summary>
    private void SpendPasswordCheckTime(string password) =>
        passwordHasher.HashPassword(new Broker { Name = string.Empty }, password);

    [LoggerMessage(LogLevel.Warning, "Entrada recusada: o e-mail informado não tem cadastro.")]
    private static partial void LogUnknownEmail(ILogger logger);
}
