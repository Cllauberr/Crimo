using Crimo.Application.Knowledge;
using Crimo.Domain.Audit;
using Crimo.Domain.Knowledge;
using Crimo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Infrastructure.Knowledge;

internal class KnowledgeRepository(CrimoDbContext context) : IKnowledgeRepository
{
    public async Task<IReadOnlyList<Property>> ListPropertiesAsync(Guid brokerId, CancellationToken cancellationToken) =>
        await context.Properties
            .AsNoTracking()
            .Where(property => property.BrokerId == brokerId)
            .OrderBy(property => property.Name)
            .ThenBy(property => property.Id)
            .ToListAsync(cancellationToken);

    public async Task<Property?> FindPropertyForUpdateAsync(
        Guid brokerId, Guid propertyId, CancellationToken cancellationToken)
    {
        await context.Database.BeginTransactionAsync(cancellationToken);

        var found = await context.Properties
            .FromSql($"SELECT * FROM property WHERE broker_id = {brokerId} AND id = {propertyId} FOR UPDATE")
            .ToListAsync(cancellationToken);

        return found.SingleOrDefault();
    }

    public async Task<IReadOnlyList<Faq>> ListFaqsAsync(Guid brokerId, CancellationToken cancellationToken) =>
        await context.Faqs
            .AsNoTracking()
            .Where(faq => faq.BrokerId == brokerId)
            .OrderBy(faq => faq.CreatedAt)
            .ThenBy(faq => faq.Id)
            .ToListAsync(cancellationToken);

    public Task<Faq?> FindFaqAsync(Guid brokerId, Guid faqId, CancellationToken cancellationToken) =>
        context.Faqs.SingleOrDefaultAsync(faq => faq.BrokerId == brokerId && faq.Id == faqId, cancellationToken);

    public void Add(Property property) => context.Properties.Add(property);

    public void Add(PropertyPriceChange change) => context.PropertyPriceChanges.Add(change);

    public void Add(Faq faq) => context.Faqs.Add(faq);

    public void Add(AuditEntry entry) => context.AuditEntries.Add(entry);

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        await context.SaveChangesAsync(cancellationToken);

        if (context.Database.CurrentTransaction is { } transaction)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }
}
