using Crimo.Domain.Audit;
using Crimo.Domain.Conversations;

namespace Crimo.Application.Conversations;

public interface IAiSettingsRepository
{
    Task<bool> IsEnabledAsync(Guid brokerId, CancellationToken cancellationToken);

    /// <summary>Trava o corretor até <see cref="SaveAsync"/>. Vazio se ele nunca mudou os ajustes.</summary>
    Task<AiSettings?> FindForUpdateAsync(Guid brokerId, CancellationToken cancellationToken);

    void Add(AiSettings settings);

    void Add(AuditEntry entry);

    Task SaveAsync(CancellationToken cancellationToken);
}
