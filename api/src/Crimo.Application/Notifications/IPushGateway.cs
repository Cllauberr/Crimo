using Crimo.Domain.Notifications;

namespace Crimo.Application.Notifications;

/// <summary>Envia o aviso ao serviço do navegador, que o entrega ao aparelho.</summary>
public interface IPushGateway
{
    /// <summary>Devolve falso quando o aparelho não aceita mais avisos: o app saiu ou a permissão foi retirada.</summary>
    Task<bool> SendAsync(PushSubscription subscription, PushNotification notification, CancellationToken cancellationToken);
}
