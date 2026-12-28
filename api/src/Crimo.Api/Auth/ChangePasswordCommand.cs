using System.Data.Common;
using Crimo.Domain.Audit;
using Crimo.Infrastructure.Identity;
using Crimo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Crimo.Api.Auth;

/// <summary>Troca a senha pelo terminal e encerra todas as sessões abertas do corretor (ADR-0007).</summary>
public static class ChangePasswordCommand
{
    public const string Name = "trocar-senha";

    public const string TerminalOnly =
        "Rode só trocar-senha, direto no terminal: a senha não pode vir no comando nem de um arquivo. A senha não mudou.";

    private const string NotChanged = "A senha não mudou.";

    /// <param name="readPassword">Lê uma linha sem mostrar o que foi digitado.</param>
    public static async Task<int> RunAsync(
        IServiceProvider services, TextReader input, Func<string> readPassword, TextWriter output)
    {
        var isCommitting = false;

        try
        {
            await output.WriteAsync("E-mail do corretor: ");
            var email = (await input.ReadLineAsync() ?? string.Empty).Trim();

            if (await FindBrokerIdAsync(services, email) is not { } brokerId)
            {
                return await FailAsync(output, $"Corretor não encontrado. {NotChanged}");
            }

            var minLength = services.GetRequiredService<IOptions<IdentityOptions>>().Value.Password.RequiredLength;
            await output.WriteAsync($"Senha nova ({minLength} caracteres ou mais, não aparece na tela): ");
            var password = readPassword();

            if (password.Length == 0)
            {
                return await FailAsync(output, $"Troca cancelada. {NotChanged}");
            }

            if (string.IsNullOrWhiteSpace(password) || password.Length < minLength || password.Length > LoginRequest.MaxLength)
            {
                return await FailAsync(
                    output, $"A senha precisa ter de {minLength} a {LoginRequest.MaxLength} caracteres, e não só espaços. {NotChanged}");
            }

            await output.WriteAsync("Repita a senha nova: ");

            if (readPassword() != password)
            {
                return await FailAsync(output, $"As senhas são diferentes. {NotChanged}");
            }

            await using var scope = services.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<CrimoDbContext>();
            await using var transaction = await context.Database.BeginTransactionAsync();

            if (!await ChangeAsync(scope.ServiceProvider, context, brokerId, password))
            {
                return await FailAsync(output, $"Não foi possível trocar a senha. {NotChanged}");
            }

            isCommitting = true;
            await transaction.CommitAsync();
        }
        catch (Exception exception) when (IsDatabaseError(exception))
        {
            // Se a conexão cai durante a confirmação, não há como saber se o banco chegou a gravar.
            return await FailAsync(output, isCommitting
                ? "O banco não confirmou a troca. Tente entrar com a senha nova; se não der, rode de novo."
                : $"Não foi possível usar o banco. Confira se ele está no ar e tente de novo. {NotChanged}");
        }

        await output.WriteLineAsync("Senha trocada. Todas as sessões abertas foram encerradas: entre de novo em cada aparelho.");
        return 0;
    }

    private static async Task<Guid?> FindBrokerIdAsync(IServiceProvider services, string email)
    {
        await using var scope = services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<UserManager<Broker>>().FindByEmailAsync(email))?.Id;
    }

    private static async Task<bool> ChangeAsync(
        IServiceProvider services, CrimoDbContext context, Guid brokerId, string password)
    {
        // Um login no mesmo instante também grava no corretor; sem a trava, ele faria a troca falhar.
        await context.Database.ExecuteSqlAsync($"SELECT 1 FROM broker WHERE id = {brokerId} FOR NO KEY UPDATE");
        var users = services.GetRequiredService<UserManager<Broker>>();

        if (await users.FindByIdAsync(brokerId.ToString()) is not { } broker)
        {
            return false;
        }

        // Os erros contados eram contra a senha antiga, e quem a esqueceu costuma chegar aqui bloqueado.
        broker.AccessFailedCount = 0;
        broker.LockoutEnd = null;
        context.AuditEntries.Add(new AuditEntry
        {
            BrokerId = brokerId,
            // O terminal não sabe quem digitou, e como corretor a troca contaria como dia de uso nos indicadores.
            Actor = AuditActor.System,
            Action = "PasswordChanged",
            Entity = nameof(Broker),
            EntityId = brokerId,
            OccurredAt = services.GetRequiredService<TimeProvider>().GetUtcNow(),
        });

        // Os dois trocam também o carimbo de segurança, que cada sessão leva no cookie.
        return (await users.RemovePasswordAsync(broker)).Succeeded
            && (await users.AddPasswordAsync(broker, password)).Succeeded;
    }

    /// <summary>O EF às vezes embrulha o erro do banco em outra exceção.</summary>
    private static bool IsDatabaseError(Exception? exception) =>
        exception is not null && (exception is DbException || IsDatabaseError(exception.InnerException));

    private static async Task<int> FailAsync(TextWriter output, string message)
    {
        await output.WriteLineAsync(message);
        return 1;
    }
}
