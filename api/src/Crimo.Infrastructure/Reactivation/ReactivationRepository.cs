using Crimo.Application.Conversations;
using Crimo.Application.Reactivation;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Infrastructure.Reactivation;

internal class ReactivationRepository(CrimoDbContext context) : IReactivationRepository
{
    public async Task<IReadOnlyList<OldContact>> ListAsync(
        Guid brokerId, DateTimeOffset quietSince, CandidateFilter filter, int count, CancellationToken cancellationToken)
    {
        var old = context.Contacts.AsNoTracking().Where(contact => contact.BrokerId == brokerId
            && contact.Stage != Stage.Won
            && contact.Consent != ConsentStatus.Revoked
            && (contact.LastMessageAt < quietSince
                || (contact.LastMessageAt == null && (contact.IsImported || contact.CreatedAt < quietSince)))
            && !context.NextActions.Any(action => action.ContactId == contact.Id
                && action.Type == NextActionType.FollowUp
                && action.Status == NextActionStatus.Pending));

        if (filter.Consent is { } consent)
        {
            old = old.Where(contact => contact.Consent == consent);
        }

        if (filter.After is { } after)
        {
            old = old.Where(contact => contact.Id.CompareTo(after) < 0);
        }

        var rows = await (
            from contact in old.OrderByDescending(contact => contact.Id).Take(count)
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
