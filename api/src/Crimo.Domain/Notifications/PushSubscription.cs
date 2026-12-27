namespace Crimo.Domain.Notifications;

/// <summary>Aparelho em que o corretor ativou os avisos (RF-008).</summary>
public class PushSubscription
{
    public const int EndpointMaxLength = 1000;

    /// <summary>
    /// Serviços de aviso do Chrome, Firefox, Edge e Safari. O sistema envia pedidos a este endereço, então ele não
    /// pode apontar para a rede interna nem para outro lugar qualquer.
    /// </summary>
    private static readonly string[] KnownHosts =
        ["fcm.googleapis.com", "push.services.mozilla.com", "notify.windows.com", "push.apple.com"];

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public required Guid BrokerId { get; init; }

    /// <summary>Endereço que o navegador criou para este aparelho. Quem o conhece pode mandar avisos: não vai ao log.</summary>
    public required string Endpoint { get; init; }

    public required string P256dh { get; init; }

    public required string Auth { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public static bool IsKnownEndpoint(string endpoint) =>
        // O Uri aceita e ignora espaço, quebra de linha e caractere nulo, que iriam para o banco.
        endpoint.All(character => character is > ' ' and <= '~')
        && Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.IsDefaultPort
        && uri.UserInfo.Length == 0
        && KnownHosts.Any(host => uri.IdnHost == host || uri.IdnHost.EndsWith($".{host}", StringComparison.Ordinal));
}
