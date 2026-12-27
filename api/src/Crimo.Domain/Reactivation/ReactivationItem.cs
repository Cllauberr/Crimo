namespace Crimo.Domain.Reactivation;

public enum ReactivationItemStatus
{
    Waiting,

    /// <summary>A mensagem foi gravada. Se ela saiu mesmo, quem sabe é a própria mensagem.</summary>
    Started,
    Skipped,
}

/// <summary>Um cliente do lote.</summary>
public class ReactivationItem
{
    public const int ReasonMaxLength = 200;

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public required Guid BatchId { get; init; }

    public required Guid ContactId { get; init; }

    public ReactivationItemStatus Status { get; private set; } = ReactivationItemStatus.Waiting;

    /// <summary>Por que a mensagem não foi enviada, em palavras para o corretor.</summary>
    public string? Reason { get; private set; }

    public Guid? MessageId { get; private set; }

    public void Start(Guid messageId)
    {
        Status = ReactivationItemStatus.Started;
        MessageId = messageId;
    }

    public void Skip(string reason)
    {
        Status = ReactivationItemStatus.Skipped;
        Reason = reason;
    }
}
