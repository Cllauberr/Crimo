using Crimo.Domain.Audit;
using Crimo.Domain.Conversations;

namespace Crimo.Application.Conversations;

/// <summary>O corretor liga e desliga a IA inteira (RF-007).</summary>
public class AiSettingsService(IAiSettingsRepository repository, TimeProvider clock)
{
    public async Task SetEnabledAsync(Guid brokerId, bool isEnabled, CancellationToken cancellationToken)
    {
        var settings = await repository.FindForUpdateAsync(brokerId, cancellationToken);

        if (settings is null)
        {
            settings = new AiSettings { BrokerId = brokerId };
            repository.Add(settings);
        }

        if (settings.IsEnabled != isEnabled)
        {
            settings.IsEnabled = isEnabled;
            repository.Add(new AuditEntry
            {
                BrokerId = brokerId,
                Actor = AuditActor.Broker,
                Action = isEnabled ? AuditAction.TurnedOn : AuditAction.TurnedOff,
                Entity = nameof(AiSettings),
                EntityId = brokerId,
                OccurredAt = clock.GetUtcNow(),
            });
        }

        await repository.SaveAsync(cancellationToken);
    }
}
