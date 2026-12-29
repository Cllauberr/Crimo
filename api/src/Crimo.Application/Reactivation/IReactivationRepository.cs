using Crimo.Application.Conversations;
using Crimo.Domain.Contacts;
using Crimo.Domain.Reactivation;

namespace Crimo.Application.Reactivation;

/// <param name="UnansweredTemplates">Modelos seguidos que o cliente não respondeu.</param>
/// <param name="Facts">Os fatos atuais, sem os substituídos.</param>
public record OldContact(ConversationTarget Target, int UnansweredTemplates, IReadOnlyList<ContactFact> Facts)
{
    /// <summary>Por que não dá para enviar, em palavras para o corretor. Vazio quando dá.</summary>
    public string? FindObstacle() =>
        TemplateService.FindObstacle(Target, MessageTemplate.Reactivation, UnansweredTemplates);
}

public interface IReactivationRepository
{
    /// <summary>
    /// Quem não conversa desde <paramref name="quietSince"/>, não comprou, não recusou, não tem retomada marcada e não
    /// está esperando a vez em um lote.
    /// Do cadastro mais novo para o mais antigo.
    /// </summary>
    Task<IReadOnlyList<OldContact>> ListAsync(
        Guid brokerId, DateTimeOffset quietSince, CandidateFilter filter, int count, CancellationToken cancellationToken);

    /// <summary>Os mesmos critérios da lista, só para estes clientes. Quem não atende fica de fora.</summary>
    Task<IReadOnlyList<OldContact>> FindAsync(
        Guid brokerId, DateTimeOffset quietSince, IReadOnlyCollection<Guid> contactIds, CancellationToken cancellationToken);

    /// <summary>O número do corretor no WhatsApp. Vazio quando falta ligar.</summary>
    Task<string?> FindPhoneNumberIdAsync(Guid brokerId, CancellationToken cancellationToken);

    Task<BatchProgress?> FindLatestBatchAsync(Guid brokerId, CancellationToken cancellationToken);

    /// <summary>O cliente do item, se ainda espera a vez.</summary>
    Task<Guid?> FindWaitingContactAsync(Guid itemId, CancellationToken cancellationToken);

    Task<(ReactivationBatch Batch, ReactivationItem Item)?> FindWaitingAsync(
        Guid itemId, CancellationToken cancellationToken);

    /// <summary>Quantos clientes do lote recusaram mensagens depois que ele começou.</summary>
    Task<int> CountRefusalsAsync(ReactivationBatch batch, CancellationToken cancellationToken);

    /// <summary>Quando foi gravada a última mensagem de lote deste corretor.</summary>
    Task<DateTimeOffset?> FindLatestStartAsync(Guid brokerId, CancellationToken cancellationToken);

    void Add(ReactivationBatch batch);

    void Add(ReactivationItem item);
}
