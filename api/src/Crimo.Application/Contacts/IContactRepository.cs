using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;

namespace Crimo.Application.Contacts;

/// <summary>Toda busca exige o corretor: um nunca vê o cliente do outro (RNF-014).</summary>
public interface IContactRepository
{
    Task<Contact?> FindAsync(Guid brokerId, Guid contactId, CancellationToken cancellationToken);

    Task<Guid?> FindIdByPhoneAsync(Guid brokerId, string phone, CancellationToken cancellationToken);

    /// <summary>Do cadastro mais novo para o mais antigo, começando depois de <see cref="ContactFilter.After"/>.</summary>
    Task<IReadOnlyList<Contact>> ListAsync(Guid brokerId, ContactFilter filter, int count, CancellationToken cancellationToken);

    void Add(Contact contact);

    void Add(StageChange change);

    void Add(AuditEntry entry);

    /// <summary>Devolve falso, sem gravar nada, quando outro cadastro do corretor já usa o telefone.</summary>
    Task<bool> TrySaveAsync(CancellationToken cancellationToken);
}
