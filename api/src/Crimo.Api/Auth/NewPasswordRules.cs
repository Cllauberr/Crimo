using System.Text;
using Crimo.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace Crimo.Api.Auth;

/// <summary>Confere a senha nova antes de gravá-la, para a recusa sair em português e sem o código do Identity.</summary>
public static class NewPasswordRules
{
    /// <returns>O motivo de a senha não servir, ou nulo.</returns>
    public static async Task<string?> FindRefusalAsync(IServiceProvider services, Broker broker, string password)
    {
        await using var scope = services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<Broker>>();
        var minLength = users.Options.Password.RequiredLength;

        if (string.IsNullOrWhiteSpace(password) || password.Length < minLength || password.Length > LoginRequest.MaxLength)
        {
            return $"A senha precisa ter de {minLength} a {LoginRequest.MaxLength} caracteres, e não só espaços.";
        }

        // Apagar um emoji no terminal tira só a metade dele, e o cálculo do hash lança exceção com a outra metade.
        if (password.EnumerateRunes().Contains(Rune.ReplacementChar))
        {
            return "A senha tem um caractere que não pode ser usado. Digite de novo, sem emoji.";
        }

        foreach (var validator in users.PasswordValidators)
        {
            var result = await validator.ValidateAsync(users, broker, password);

            if (!result.Succeeded)
            {
                return string.Join(" ", result.Errors.Select(error => error.Description));
            }
        }

        return null;
    }
}
