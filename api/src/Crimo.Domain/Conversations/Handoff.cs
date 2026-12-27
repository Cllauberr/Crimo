namespace Crimo.Domain.Conversations;

/// <summary>Conversa que a IA passou ao corretor (RF-006). Fica aberta até ele assumir ou devolver.</summary>
public class Handoff
{
    public const int SummaryMaxLength = 1000;

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public required Guid ConversationId { get; init; }

    public required HandoffReason Reason { get; init; }

    /// <summary>O que o corretor precisa saber para continuar.</summary>
    public required string Summary { get; init; }

    public required DateTimeOffset OpenedAt { get; init; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    public void Resolve(DateTimeOffset now) => ResolvedAt = now;
}
