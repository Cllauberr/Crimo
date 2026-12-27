using Crimo.Application.Conversations;
using Crimo.Domain.Contacts;

namespace Crimo.Application.Reactivation;

/// <param name="UnansweredTemplates">Modelos seguidos que o cliente não respondeu.</param>
/// <param name="Facts">Os fatos atuais, sem os substituídos.</param>
public record OldContact(ConversationTarget Target, int UnansweredTemplates, IReadOnlyList<ContactFact> Facts);

public interface IReactivationRepository
{
    /// <summary>
    /// Quem não conversa desde <paramref name="quietSince"/>, não comprou, não recusou e não tem retomada marcada.
    /// Do cadastro mais novo para o mais antigo.
    /// </summary>
    Task<IReadOnlyList<OldContact>> ListAsync(
        Guid brokerId, DateTimeOffset quietSince, CandidateFilter filter, int count, CancellationToken cancellationToken);
}
