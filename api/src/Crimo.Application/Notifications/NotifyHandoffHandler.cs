using System.Text.Json;
using Crimo.Application.Jobs;

namespace Crimo.Application.Notifications;

/// <summary>Repetir o trabalho pode repetir o aviso, mas o aparelho troca o anterior em vez de mostrar dois.</summary>
public class NotifyHandoffHandler(IPushSubscriptionRepository subscriptions, IPushGateway push) : IJobHandler
{
    public string Type => NotifyHandoffJob.Type;

    public async Task HandleAsync(JsonElement payload, CancellationToken cancellationToken)
    {
        var handoffId = payload.Deserialize<NotifyHandoffJob>(JsonSerializerOptions.Web)!.HandoffId;

        if (await subscriptions.FindOpenHandoffAsync(handoffId, cancellationToken) is not { } handoff)
        {
            return;
        }

        var notification = new PushNotification(
            "Uma conversa espera você",
            "Toque para ver e responder.",
            $"/clientes/{handoff.ContactId}#conversa",
            $"handoff-{handoffId}");
        var failures = new List<Exception>();

        foreach (var subscription in await subscriptions.ListAsync(handoff.BrokerId, cancellationToken))
        {
            try
            {
                if (!await push.SendAsync(subscription, notification, cancellationToken))
                {
                    await subscriptions.DeleteAsync(subscription.Id, cancellationToken);
                }
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Um aparelho com problema não pode deixar os outros sem aviso.
                failures.Add(exception);
            }
        }

        if (failures.Count > 0)
        {
            throw new AggregateException(failures);
        }
    }

    /// <summary>Sem aviso, a conversa continua no topo da lista do dia (RF-008).</summary>
    public Task GiveUpAsync(JsonElement payload, CancellationToken cancellationToken) => Task.CompletedTask;
}
