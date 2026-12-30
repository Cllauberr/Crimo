using Crimo.Domain.Audit;
using Crimo.Domain.Knowledge;

namespace Crimo.Application.Knowledge;

/// <summary>Base de imóveis e perguntas frequentes que a IA consulta (RF-015).</summary>
public class KnowledgeService(IKnowledgeRepository knowledge, TimeProvider clock)
{
    public async Task<Property> CreatePropertyAsync(
        Guid brokerId, PropertyDetails details, CancellationToken cancellationToken)
    {
        var property = Property.Create(brokerId, details, clock.GetUtcNow());
        knowledge.Add(property);

        await SaveAsync(brokerId, AuditAction.Created, nameof(Property), property.Id, cancellationToken);
        return property;
    }

    /// <summary>Devolve nada quando o imóvel não é deste corretor.</summary>
    public async Task<Property?> UpdatePropertyAsync(
        Guid brokerId, Guid propertyId, PropertyDetails details, CancellationToken cancellationToken)
    {
        var property = await knowledge.FindPropertyForUpdateAsync(brokerId, propertyId, cancellationToken);
        var oldPrice = property?.Price;

        if (property is null || !property.Update(details))
        {
            return property;
        }

        if (property.Price != oldPrice)
        {
            knowledge.Add(new PropertyPriceChange
            {
                PropertyId = property.Id,
                OldPrice = oldPrice!.Value,
                NewPrice = property.Price,
                ChangedAt = clock.GetUtcNow(),
            });
        }

        await SaveAsync(brokerId, AuditAction.Updated, nameof(Property), property.Id, cancellationToken);
        return property;
    }

    public async Task<Faq> CreateFaqAsync(
        Guid brokerId, string question, string answer, bool isActive, CancellationToken cancellationToken)
    {
        var faq = Faq.Create(brokerId, question, answer, isActive, clock.GetUtcNow());
        knowledge.Add(faq);

        await SaveAsync(brokerId, AuditAction.Created, nameof(Faq), faq.Id, cancellationToken);
        return faq;
    }

    /// <summary>Devolve nada quando a pergunta não é deste corretor.</summary>
    public async Task<Faq?> UpdateFaqAsync(
        Guid brokerId, Guid faqId, string question, string answer, bool isActive, CancellationToken cancellationToken)
    {
        var faq = await knowledge.FindFaqAsync(brokerId, faqId, cancellationToken);

        if (faq is not null && faq.Update(question, answer, isActive))
        {
            await SaveAsync(brokerId, AuditAction.Updated, nameof(Faq), faq.Id, cancellationToken);
        }

        return faq;
    }

    private Task SaveAsync(
        Guid brokerId, AuditAction action, string entity, Guid entityId, CancellationToken cancellationToken)
    {
        knowledge.Add(new AuditEntry
        {
            BrokerId = brokerId,
            Actor = AuditActor.Broker,
            Action = action,
            Entity = entity,
            EntityId = entityId,
            OccurredAt = clock.GetUtcNow(),
        });

        return knowledge.SaveAsync(cancellationToken);
    }
}
