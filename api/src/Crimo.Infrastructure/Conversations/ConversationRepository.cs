using Crimo.Application.Conversations;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Infrastructure.Conversations;

internal class ConversationRepository(CrimoDbContext context) : IConversationRepository
{
    public async Task<Guid?> LockBrokerAsync(string phoneNumberId, CancellationToken cancellationToken)
    {
        await context.Database.BeginTransactionAsync(cancellationToken);

        // NO KEY: o corretor continua podendo cadastrar clientes enquanto as mensagens chegam.
        var found = await context.Database
            .SqlQuery<Guid>(
                $"SELECT id AS \"Value\" FROM broker WHERE whatsapp_phone_number_id = {phoneNumberId} FOR NO KEY UPDATE")
            .ToListAsync(cancellationToken);

        if (found is [var brokerId])
        {
            return brokerId;
        }

        // O mesmo evento pode trazer mensagens de outro número, que abrem outra transação.
        await context.Database.RollbackTransactionAsync(cancellationToken);
        return null;
    }

    public Task<bool> HasMessageAsync(string externalId, CancellationToken cancellationToken) =>
        context.Messages.AnyAsync(message => message.ExternalId == externalId, cancellationToken);

    public Task<Contact?> FindContactByUserIdAsync(Guid brokerId, string userId, CancellationToken cancellationToken) =>
        context.Contacts.SingleOrDefaultAsync(
            contact => contact.BrokerId == brokerId && contact.WhatsAppUserId == userId, cancellationToken);

    public Task<Contact?> FindContactByPhoneAsync(Guid brokerId, string phone, CancellationToken cancellationToken) =>
        context.Contacts.SingleOrDefaultAsync(
            contact => contact.BrokerId == brokerId && contact.Phone == phone, cancellationToken);

    public Task<Conversation?> FindAsync(Guid contactId, CancellationToken cancellationToken) =>
        context.Conversations.SingleOrDefaultAsync(conversation => conversation.ContactId == contactId, cancellationToken);

    public async Task<IReadOnlyList<Message>> ListMessagesAsync(
        Guid contactId, Guid? after, int count, CancellationToken cancellationToken)
    {
        var messages =
            from message in context.Messages.AsNoTracking()
            join conversation in context.Conversations on message.ConversationId equals conversation.Id
            where conversation.ContactId == contactId
            select message;
        var query = messages;

        if (after is not null)
        {
            // O WhatsApp informa a hora em segundos; no mesmo segundo, vale a ordem de chegada.
            query =
                from message in messages
                from cursor in messages.Where(candidate => candidate.Id == after)
                where message.SentAt < cursor.SentAt
                    || (message.SentAt == cursor.SentAt && message.CreatedAt < cursor.CreatedAt)
                select message;
        }

        return await query
            .OrderByDescending(message => message.SentAt)
            .ThenByDescending(message => message.CreatedAt)
            .Take(count)
            .ToListAsync(cancellationToken);
    }

    public Task UpdateStatusAsync(
        string externalId,
        MessageStatus status,
        IReadOnlyList<MessageStatus> replaced,
        CancellationToken cancellationToken) =>
        context.Messages
            .Where(message => message.ExternalId == externalId && replaced.Contains(message.Status))
            .ExecuteUpdateAsync(message => message.SetProperty(item => item.Status, status), cancellationToken);

    public void Add(Contact contact) => context.Contacts.Add(contact);

    public void Add(NextAction action) => context.NextActions.Add(action);

    public void Add(AuditEntry entry) => context.AuditEntries.Add(entry);

    public void Add(Conversation conversation) => context.Conversations.Add(conversation);

    public void Add(Message message) => context.Messages.Add(message);

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        await context.SaveChangesAsync(cancellationToken);
        // Um lote pode ter mil mensagens; guardar todas deixaria cada gravação mais lenta que a anterior.
        context.ChangeTracker.Clear();
    }

    public Task CommitAsync(CancellationToken cancellationToken) =>
        context.Database.CommitTransactionAsync(cancellationToken);
}
