using Crimo.Infrastructure.Identity;
using Crimo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;

namespace Crimo.Api.Auth;

/// <summary>Cria o usuário pelo terminal, porque o sistema não tem cadastro público.</summary>
public static class CreateBrokerCommand
{
    public const string Name = "criar-corretor";

    public const string NoArguments = $"Rode só criar-corretor: a senha não pode vir no comando. {NotCreated}";

    private const string NotCreated = "Corretor não criado.";

    /// <param name="readPassword">
    /// Lê uma linha sem mostrar o que foi digitado. Sem ele, a senha vem de <paramref name="input"/>, como na automação.
    /// </param>
    public static async Task<int> RunAsync(
        IServiceProvider services, TextReader input, TextWriter output, Func<string>? readPassword = null)
    {
        var name = (await AskAsync("Nome: ", input, output)).Trim();
        var email = (await AskAsync("E-mail: ", input, output)).Trim();

        if (name.Length == 0 || email.Length == 0)
        {
            await output.WriteLineAsync($"Informe o nome e o e-mail. {NotCreated}");
            return 1;
        }

        if (email.Length > LoginRequest.MaxLength)
        {
            await output.WriteLineAsync($"O e-mail pode ter até {LoginRequest.MaxLength} caracteres. {NotCreated}");
            return 1;
        }

        var broker = new Broker { Name = name, Email = email, UserName = email };
        var (password, refusal) = readPassword is null
            ? await ReadVisiblePasswordAsync(services, broker, input, output)
            : await HiddenPasswordPrompt.AskTwiceAsync(
                services, broker, "Senha", "Cadastro cancelado.", readPassword, output);

        if (refusal is not null)
        {
            await output.WriteLineAsync($"{refusal} {NotCreated}");
            return 1;
        }

        await using var scope = services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Broker>>();
        IdentityResult result;

        try
        {
            result = await users.CreateAsync(broker, password);
        }
        catch (Exception exception) when (DatabaseErrors.IsDatabaseError(exception))
        {
            // Se a conexão cai durante a gravação, não há como saber se o banco chegou a gravar.
            await output.WriteLineAsync(
                "Não foi possível usar o banco, e o corretor pode não ter sido criado. Confira se o banco está no ar e tente de novo.");
            return 1;
        }

        foreach (var error in result.Errors)
        {
            await output.WriteLineAsync($"{error.Code}: {error.Description}");
        }

        await output.WriteLineAsync(result.Succeeded ? "Corretor criado." : NotCreated);
        return result.Succeeded ? 0 : 1;
    }

    private static async Task<(string Password, string? Refusal)> ReadVisiblePasswordAsync(
        IServiceProvider services, Broker broker, TextReader input, TextWriter output)
    {
        var password = await AskAsync("Senha (12 caracteres ou mais, aparece na tela): ", input, output);
        return (password, await NewPasswordRules.FindRefusalAsync(services, broker, password));
    }

    private static async Task<string> AskAsync(string question, TextReader input, TextWriter output)
    {
        await output.WriteAsync(question);
        return await input.ReadLineAsync() ?? string.Empty;
    }
}
