using Crimo.Application.Conversations;
using Crimo.Application.Reactivation;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Domain.Reactivation;
using Crimo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Infrastructure.Reactivation;

internal class ReactivationRepository(CrimoDbContext context) : IReactivationRepository
{
    public async Task<IReadOnlyList<OldContact>> ListAsync(
        Guid brokerId, DateTimeOffset quietSince, CandidateFilter filter, int count, CancellationToken cancellationToken)
    {
        var old = OldContacts(brokerId, quietSince);

        if (filter.Consent is { } consent)
        {
            old = old.Where(contact => contact.Consent == consent);
        }

        if (filter.After is { } after)
        {
            old = old.Where(contact => contact.Id.CompareTo(after) < 0);
        }

        return await LoadAsync(old.OrderByDescending(contact => contact.Id).Take(count), cancellationToken);
    }

    public Task<IReadOnlyList<OldContact>> FindAsync(
        Guid brokerId, DateTimeOffset quietSince, IReadOnlyCollection<Guid> contactIds, CancellationToken cancellationToken) =>
        LoadAsync(
            OldContacts(brokerId, quietSince).Where(contact => contactIds.Contains(contact.Id)), cancellationToken);

    public Task<string?> FindPhoneNumberIdAsync(Guid brokerId, CancellationToken cancellationToken) =>
        context.Users
            .Where(broker => broker.Id == brokerId)
            .Select(broker => broker.WhatsAppPhoneNumberId)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<BatchProgress?> FindLatestBatchAsync(Guid brokerId, CancellationToken cancellationToken)
    {
        var batch = await context.ReactivationBatches.AsNoTracking()
            .Where(batch => batch.BrokerId == brokerId)
            .OrderByDescending(batch => batch.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (batch is null)
        {
            return null;
        }

        var rows = await (
            from item in context.ReactivationItems.AsNoTracking()
            join contact in context.Contacts.AsNoTracking() on item.ContactId equals contact.Id
            join found in context.Messages on item.MessageId equals (Guid?)found.Id into messages
            from message in messages.DefaultIfEmpty()
            where item.BatchId == batch.Id
            orderby item.Id
            select new { Item = item, Contact = contact, MessageStatus = (MessageStatus?)message.Status })
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
        {
            // Os dados de todos os clientes do lote foram excluídos.
            return null;
        }

        return new BatchProgress(batch, [.. rows.Select(row => (row.Item.Status, row.MessageStatus) switch
        {
            (ReactivationItemStatus.Skipped, _) =>
                new BatchItemProgress(row.Contact, BatchItemStatus.NotSent, row.Item.Reason),
            (_, MessageStatus.Failed) =>
                new BatchItemProgress(row.Contact, BatchItemStatus.NotSent, "A mensagem não saiu."),
            (ReactivationItemStatus.Waiting, _) or (_, MessageStatus.Queued) =>
                new BatchItemProgress(row.Contact, BatchItemStatus.Waiting, Reason: null),
            _ => new BatchItemProgress(row.Contact, BatchItemStatus.Sent, Reason: null),
        })]);
    }

    public Task<Guid?> FindWaitingContactAsync(Guid itemId, CancellationToken cancellationToken) =>
        context.ReactivationItems
            .Where(item => item.Id == itemId && item.Status == ReactivationItemStatus.Waiting)
            .Select(item => (Guid?)item.ContactId)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<(ReactivationBatch Batch, ReactivationItem Item)?> FindWaitingAsync(
        Guid itemId, CancellationToken cancellationToken)
    {
        var found = await (
            from item in context.ReactivationItems
            join batch in context.ReactivationBatches on item.BatchId equals batch.Id
            where item.Id == itemId && item.Status == ReactivationItemStatus.Waiting
            select new { Batch = batch, Item = item }).SingleOrDefaultAsync(cancellationToken);

        return found is null ? null : (found.Batch, found.Item);
    }

    public Task<int> CountRefusalsAsync(ReactivationBatch batch, CancellationToken cancellationToken) => (
        from item in context.ReactivationItems
            // Quem recusou e pediu a exclusão dos dados continua contando.
        join contact in context.Contacts.IgnoreQueryFilters() on item.ContactId equals contact.Id
        where item.BatchId == batch.Id
            && contact.Consent == ConsentStatus.Revoked
            && contact.ConsentRecordedAt > batch.CreatedAt
        select item).CountAsync(cancellationToken);

    public Task<DateTimeOffset?> FindLatestStartAsync(Guid brokerId, CancellationToken cancellationToken) => (
        from item in context.ReactivationItems
        join batch in context.ReactivationBatches on item.BatchId equals batch.Id
        join message in context.Messages on item.MessageId equals (Guid?)message.Id
        where batch.BrokerId == brokerId
        select (DateTimeOffset?)message.CreatedAt).MaxAsync(cancellationToken);

    public void Add(ReactivationBatch batch) => context.ReactivationBatches.Add(batch);

    public void Add(ReactivationItem item) => context.ReactivationItems.Add(item);

    private IQueryable<Contact> OldContacts(Guid brokerId, DateTimeOffset quietSince) =>
        context.Contacts.AsNoTracking().Where(contact => contact.BrokerId == brokerId
            && contact.Stage != Stage.Won
            && contact.Consent != ConsentStatus.Revoked
            && (contact.LastMessageAt < quietSince
                || (contact.LastMessageAt == null && (contact.IsImported || contact.CreatedAt < quietSince)))
            && !context.NextActions.Any(action => action.ContactId == contact.Id
                && action.Type == NextActionType.FollowUp
                && action.Status == NextActionStatus.Pending)
            && !context.ReactivationItems.Any(item => item.ContactId == contact.Id
                && item.Status == ReactivationItemStatus.Waiting));

    private async Task<IReadOnlyList<OldContact>> LoadAsync(
        IQueryable<Contact> old, CancellationToken cancellationToken)
    {
        var rows = await (
            from contact in old
            join broker in context.Users on contact.BrokerId equals broker.Id
            join found in context.Conversations.AsNoTracking() on contact.Id equals found.ContactId into conversations
            from conversation in conversations.DefaultIfEmpty()
            orderby contact.Id descending
            select new
            {
                Contact = contact,
                Conversation = conversation,
                broker.WhatsAppPhoneNumberId,
                IsAiEnabled = !context.AiSettings.Any(settings => settings.BrokerId == broker.Id && !settings.IsEnabled),
                Unanswered = context.Messages.Count(message => message.ConversationId == conversation.Id
                    && message.Type == MessageType.Template
                    && message.Status != MessageStatus.Failed
                    && !context.Messages.Any(received => received.ConversationId == conversation.Id
                        && received.Author == MessageAuthor.Contact
                        && received.CreatedAt > message.CreatedAt)),
            }).ToListAsync(cancellationToken);

        var ids = rows.ConvertAll(row => row.Contact.Id);
        var facts = (await context.ContactFacts.AsNoTracking()
            .Where(fact => ids.Contains(fact.ContactId) && fact.Status != FactStatus.Superseded)
            .ToListAsync(cancellationToken))
            .ToLookup(fact => fact.ContactId);

        return [.. rows.Select(row => new OldContact(
            new ConversationTarget(
                row.Contact,
                // Quem nunca escreveu ainda não tem conversa.
                row.Conversation ?? new Conversation { ContactId = row.Contact.Id, CreatedAt = row.Contact.CreatedAt },
                row.WhatsAppPhoneNumberId,
                row.IsAiEnabled),
            row.Unanswered,
            [.. facts[row.Contact.Id]]))];
    }
}
