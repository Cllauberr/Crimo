using Crimo.Domain.Notifications;

namespace Crimo.Application.Notifications;

public interface IPushSubscriptionRepository
{
    /// <summary>Grava na hora. O aparelho já ativado muda de corretor e de chaves, em vez de receber em dobro.</summary>
    Task SaveAsync(PushSubscription subscription, CancellationToken cancellationToken);

    Task<IReadOnlyList<PushSubscription>> ListAsync(Guid brokerId, CancellationToken cancellationToken);

    Task DeleteAsync(Guid subscriptionId, CancellationToken cancellationToken);

    /// <summary>Vazio quando o corretor já assumiu ou devolveu a conversa.</summary>
    Task<OpenHandoff?> FindOpenHandoffAsync(Guid handoffId, CancellationToken cancellationToken);
}

public record OpenHandoff(Guid BrokerId, Guid ContactId);
