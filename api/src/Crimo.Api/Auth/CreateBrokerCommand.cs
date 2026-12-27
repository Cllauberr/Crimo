using Crimo.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace Crimo.Api.Auth;

/// <summary>Cria o usuário pelo terminal, porque o sistema não tem cadastro público.</summary>
public static class CreateBrokerCommand
{
    public const string Name = "criar-corretor";

    public static async Task<int> RunAsync(IServiceProvider services, TextReader input, TextWriter output)
    {
        var name = (await AskAsync("Nome: ", input, output)).Trim();
        var email = (await AskAsync("E-mail: ", input, output)).Trim();
        var password = await AskAsync("Senha (12 caracteres ou mais, aparece na tela): ", input, output);

        if (name.Length == 0 || email.Length == 0)
        {
            await output.WriteLineAsync("Informe o nome e o e-mail.");
            return 1;
        }

        if (email.Length > LoginRequest.MaxLength || password.Length > LoginRequest.MaxLength)
        {
            await output.WriteLineAsync($"O e-mail e a senha podem ter até {LoginRequest.MaxLength} caracteres.");
            return 1;
        }

        await using var scope = services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Broker>>();
        var result = await users.CreateAsync(new Broker { Name = name, Email = email, UserName = email }, password);

        foreach (var error in result.Errors)
        {
            await output.WriteLineAsync($"{error.Code}: {error.Description}");
        }

        await output.WriteLineAsync(result.Succeeded ? "Corretor criado." : "Corretor não criado.");
        return result.Succeeded ? 0 : 1;
    }

    private static async Task<string> AskAsync(string question, TextReader input, TextWriter output)
    {
        await output.WriteAsync(question);
        return await input.ReadLineAsync() ?? string.Empty;
    }
}
