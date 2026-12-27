using Crimo.Domain.Audit;
using Crimo.Domain.Knowledge;

namespace Crimo.Application.Knowledge;

/// <summary>Toda busca exige o corretor: um nunca vê o cadastro do outro (RNF-014).</summary>
public interface IKnowledgeRepository
{
    /// <summary>Em ordem de nome.</summary>
    Task<IReadOnlyList<Property>> ListPropertiesAsync(Guid brokerId, CancellationToken cancellationToken);

    /// <summary>Trava o imóvel até <see cref="SaveAsync"/>, para o histórico de preço ficar na ordem certa.</summary>
    Task<Property?> FindPropertyForUpdateAsync(Guid brokerId, Guid propertyId, CancellationToken cancellationToken);

    /// <summary>Em ordem de cadastro.</summary>
    Task<IReadOnlyList<Faq>> ListFaqsAsync(Guid brokerId, CancellationToken cancellationToken);

    Task<Faq?> FindFaqAsync(Guid brokerId, Guid faqId, CancellationToken cancellationToken);

    void Add(Property property);

    void Add(PropertyPriceChange change);

    void Add(Faq faq);

    void Add(AuditEntry entry);

    Task SaveAsync(CancellationToken cancellationToken);
}
