using Crimo.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Crimo.Api.Auth;

/// <summary>Pede uma senha nova duas vezes no terminal, sem mostrá-la.</summary>
public static class HiddenPasswordPrompt
{
    /// <param name="broker">De quem é a senha, para ela não ser o nome nem o e-mail.</param>
    /// <param name="readPassword">Lê uma linha sem mostrar o que foi digitado.</param>
    /// <returns>A senha, ou o motivo de ela não servir.</returns>
    public static async Task<(string Password, string? Refusal)> AskTwiceAsync(
        IServiceProvider services,
        Broker broker,
        string label,
        string cancelled,
        Func<string> readPassword,
        TextWriter output)
    {
        var minLength = services.GetRequiredService<IOptions<IdentityOptions>>().Value.Password.RequiredLength;
        await output.WriteAsync($"{label} ({minLength} caracteres ou mais, não aparece na tela): ");
        var password = readPassword();

        if (password.Length == 0)
        {
            return (string.Empty, cancelled);
        }

        if (await NewPasswordRules.FindRefusalAsync(services, broker, password) is { } refusal)
        {
            return (string.Empty, refusal);
        }

        await output.WriteAsync($"Repita a {label.ToLowerInvariant()}: ");
        return readPassword() == password ? (password, null) : (string.Empty, "As senhas são diferentes.");
    }
}
