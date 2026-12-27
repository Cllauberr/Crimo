using Crimo.Domain.Contacts;
using Crimo.Domain.Reactivation;

namespace Crimo.Application.Reactivation;

public enum BatchStatus
{
    Sending,
    Finished,

    /// <summary>Clientes demais pediram para parar.</summary>
    Interrupted,
}

public enum BatchItemStatus
{
    Waiting,
    Sent,
    NotSent,
}

public record BatchItemProgress(Contact Contact, BatchItemStatus Status, string? Reason);

/// <summary>Como está o lote agora.</summary>
public record BatchProgress(ReactivationBatch Batch, IReadOnlyList<BatchItemProgress> Items)
{
    public BatchStatus Status => Batch.InterruptedAt is not null ? BatchStatus.Interrupted
        : Items.Any(item => item.Status == BatchItemStatus.Waiting) ? BatchStatus.Sending
        : BatchStatus.Finished;
}

public abstract record StartBatchResult
{
    public sealed record Started(ReactivationBatch Batch) : StartBatchResult;

    /// <summary>Nada foi enviado a ninguém.</summary>
    /// <param name="ContactIds">Quem impede o lote. Vazio quando o motivo vale para todos.</param>
    public sealed record Refused(string Reason, IReadOnlyList<Guid> ContactIds) : StartBatchResult;
}
