namespace Crimo.Domain.Audit;

/// <summary>Quem fez o quê e quando (RF-024). Nunca guarda o conteúdo alterado.</summary>
public class AuditEntry
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public required Guid BrokerId { get; init; }

    public required AuditActor Actor { get; init; }

    public required AuditAction Action { get; init; }

    public required string Entity { get; init; }

    public required Guid EntityId { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }
}
