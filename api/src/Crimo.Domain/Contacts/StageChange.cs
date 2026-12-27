using Crimo.Domain.Audit;

namespace Crimo.Domain.Contacts;

/// <summary>Uma passagem de etapa, para o histórico do cliente (RF-017).</summary>
public class StageChange
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public required Guid ContactId { get; init; }

    public required Stage FromStage { get; init; }

    public required Stage ToStage { get; init; }

    public required AuditActor ChangedBy { get; init; }

    public required DateTimeOffset ChangedAt { get; init; }
}
