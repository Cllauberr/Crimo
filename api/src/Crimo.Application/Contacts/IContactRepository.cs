using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;

namespace Crimo.Application.Contacts;

/// <summary>Toda busca exige o corretor: um nunca vê o cliente do outro (RNF-014).</summary>
public interface IContactRepository
{
    Task<Contact?> FindAsync(Guid brokerId, Guid contactId, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid brokerId, Guid contactId, CancellationToken cancellationToken);

    /// <summary>
    /// Trava o cliente até <see cref="TrySaveAsync"/> ou o fim do pedido. Use quando a mudança depende
    /// do valor atual: outro pedido para o mesmo cliente espera a vez.
    /// </summary>
    Task<Contact?> FindForUpdateAsync(Guid brokerId, Guid contactId, CancellationToken cancellationToken);

    Task<Guid?> FindIdByPhoneAsync(Guid brokerId, string phone, CancellationToken cancellationToken);

    /// <summary>Trava o corretor até <see cref="TrySaveAsync"/>: duas listas iguais entram uma de cada vez.</summary>
    Task LockBrokerAsync(Guid brokerId, CancellationToken cancellationToken);

    /// <summary>Quais destes telefones já têm cadastro.</summary>
    Task<IReadOnlySet<string>> FindUsedPhonesAsync(
        Guid brokerId, IReadOnlyCollection<string> phones, CancellationToken cancellationToken);

    Task<Guid?> FindContactIdOfActionAsync(Guid brokerId, Guid actionId, CancellationToken cancellationToken);

    /// <summary>As pendentes primeiro, da mais próxima para a mais distante. Confira antes de quem é o cliente.</summary>
    Task<IReadOnlyList<NextAction>> ListActionsAsync(Guid contactId, CancellationToken cancellationToken);

    /// <summary>Conta também o que foi adicionado ou mudado e ainda não foi gravado.</summary>
    Task<bool> HasPendingActionAsync(Guid contactId, CancellationToken cancellationToken);

    /// <summary>Os fatos atuais, sem os substituídos. Confira antes de quem é o cliente.</summary>
    Task<IReadOnlyList<ContactFact>> ListFactsAsync(Guid contactId, CancellationToken cancellationToken);

    /// <summary>Conta também os substituídos.</summary>
    Task<bool> HasFactAsync(Guid contactId, Guid factId, CancellationToken cancellationToken);

    /// <summary>Ações pendentes de todos os clientes que vencem antes do instante, da mais antiga para a mais nova.</summary>
    Task<IReadOnlyList<DueAction>> ListDueActionsAsync(Guid brokerId, DateTimeOffset before, CancellationToken cancellationToken);

    /// <summary>Do cadastro mais novo para o mais antigo, começando depois de <see cref="ContactFilter.After"/>.</summary>
    Task<IReadOnlyList<Contact>> ListAsync(Guid brokerId, ContactFilter filter, int count, CancellationToken cancellationToken);

    void Add(Contact contact);

    void Add(StageChange change);

    void Add(ConsentRecord record);

    void Add(ContactFact fact);

    void Add(NextAction action);

    void Add(AuditEntry entry);

    /// <summary>
    /// Apaga a conversa, os fatos, os aceites, as ações, as etapas e os trabalhos do cliente, já travado junto com o
    /// corretor. Vale quando <see cref="TrySaveAsync"/> gravar.
    /// </summary>
    Task DeleteHistoryAsync(Guid contactId, CancellationToken cancellationToken);

    /// <summary>Devolve falso, sem gravar nada e esquecendo o que foi adicionado, quando outro cadastro do corretor já usa o telefone.</summary>
    Task<bool> TrySaveAsync(CancellationToken cancellationToken);
}
