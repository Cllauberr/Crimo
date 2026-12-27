using Crimo.Application.Notifications;
using Crimo.Domain.Notifications;

namespace Crimo.Infrastructure.Notifications;

/// <summary>Faz de conta que avisou. Nada sai do computador (D-24).</summary>
internal class SimulatedPushGateway : IPushGateway
{
    public Task<bool> SendAsync(
        PushSubscription subscription, PushNotification notification, CancellationToken cancellationToken) =>
        Task.FromResult(true);
}
