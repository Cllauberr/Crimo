using System.Security.Cryptography;
using System.Text;

namespace Crimo.Infrastructure.WhatsApp;

/// <summary>
/// Prova de que o evento veio da Meta: HMAC-SHA256 do corpo com o segredo do aplicativo, em
/// <c>X-Hub-Signature-256: sha256=...</c>. O corpo é o recebido, byte a byte.
/// </summary>
public static class WebhookSignature
{
    private const string Prefix = "sha256=";

    public static string Create(ReadOnlySpan<byte> body, string appSecret) =>
        Prefix + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(appSecret), body));

    /// <summary>Sem segredo configurado, nada é aceito.</summary>
    public static bool IsValid(ReadOnlySpan<byte> body, string? signature, string? appSecret) =>
        !string.IsNullOrEmpty(appSecret) && AreEqual(signature, Create(body, appSecret));

    /// <summary>O tempo da comparação não revela quantos caracteres estão certos.</summary>
    public static bool AreEqual(string? received, string? expected) =>
        !string.IsNullOrEmpty(received)
        && !string.IsNullOrEmpty(expected)
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(received), Encoding.UTF8.GetBytes(expected));
}
