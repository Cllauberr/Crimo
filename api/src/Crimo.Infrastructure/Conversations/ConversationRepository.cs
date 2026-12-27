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

    public Task<Guid?> FindIdAsync(Guid contactId, CancellationToken cancellationToken) =>
        context.Conversations
            .Where(conversation => conversation.ContactId == contactId)
            .Select(conversation => (Guid?)conversation.Id)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<ConversationTarget?> FindTargetAsync(Guid conversationId, CancellationToken cancellationToken) =>
        TargetOf(conversationId).AsNoTracking().SingleOrDefaultAsync(cancellationToken);

    public async Task<ConversationTarget?> LockTargetAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        // O que foi lido antes da trava pode ter mudado, e o EF devolveria a cópia antiga.
        context.ChangeTracker.Clear();
        await context.Database.BeginTransactionAsync(cancellationToken);
        var contactId = await context.Conversations
            .Where(conversation => conversation.Id == conversationId)
            .Select(conversation => conversation.ContactId)
            .SingleOrDefaultAsync(cancellationToken);
        await LockContactAsync(contactId, cancellationToken);

        return await TargetOf(conversationId).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<ConversationTarget?> LockContactTargetAsync(
        Guid contactId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        context.ChangeTracker.Clear();
        await context.Database.BeginTransactionAsync(cancellationToken);
        await LockContactAsync(contactId, cancellationToken);

        return await context.Contacts.AnyAsync(contact => contact.Id == contactId, cancellationToken)
            ? await FindOrCreateTargetAsync(contactId, now, cancellationToken)
            : null;
    }

    public async Task<(ConversationTarget Target, NextAction Action)?> LockActionTargetAsync(
        Guid actionId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        context.ChangeTracker.Clear();
        await context.Database.BeginTransactionAsync(cancellationToken);
        var contactId = await context.NextActions
            .Where(action => action.Id == actionId)
            .Select(action => action.ContactId)
            .SingleOrDefaultAsync(cancellationToken);
        await LockContactAsync(contactId, cancellationToken);

        return await context.NextActions.SingleOrDefaultAsync(action => action.Id == actionId, cancellationToken) is { } found
            ? (await FindOrCreateTargetAsync(contactId, now, cancellationToken), found)
            : null;
    }

    public Task<Message?> FindMessageAsync(Guid messageId, CancellationToken cancellationToken) =>
        context.Messages.AsNoTracking().SingleOrDefaultAsync(message => message.Id == messageId, cancellationToken);

    public Task<int> CountUnansweredTemplatesAsync(Guid conversationId, CancellationToken cancellationToken) =>
        context.Messages.CountAsync(
            message => message.ConversationId == conversationId
                && message.Type == MessageType.Template
                && message.Status != MessageStatus.Failed
                && !context.Messages.Any(received => received.ConversationId == conversationId
                    && received.Author == MessageAuthor.Contact
                    && received.CreatedAt > message.CreatedAt),
            cancellationToken);

    public async Task<IReadOnlyList<Message>> ListRecentAsync(
        Guid conversationId, int count, CancellationToken cancellationToken)
    {
        var newestFirst = await context.Messages.AsNoTracking()
            .Where(message => message.ConversationId == conversationId)
            .OrderByDescending(message => message.CreatedAt)
            .Take(count)
            .ToListAsync(cancellationToken);

        return [.. newestFirst.AsEnumerable().Reverse()];
    }

    public async Task<IReadOnlyList<WaitingContact>> ListOpenHandoffsAsync(
        Guid brokerId, CancellationToken cancellationToken) =>
        await (
            from handoff in context.Handoffs
            join conversation in context.Conversations on handoff.ConversationId equals conversation.Id
            join contact in context.Contacts on conversation.ContactId equals contact.Id
            where contact.BrokerId == brokerId && handoff.ResolvedAt == null
            orderby handoff.OpenedAt, handoff.Id
            select new WaitingContact(contact, handoff))
        .AsNoTracking()
        .ToListAsync(cancellationToken);

    public Task<Handoff?> FindOpenHandoffAsync(Guid conversationId, CancellationToken cancellationToken) =>
        context.Handoffs.SingleOrDefaultAsync(
            handoff => handoff.ConversationId == conversationId && handoff.ResolvedAt == null, cancellationToken);

    public Task MarkSentAsync(Guid messageId, string externalId, CancellationToken cancellationToken) =>
        context.Messages
            .Where(message => message.Id == messageId)
            .ExecuteUpdateAsync(
                message => message
                    .SetProperty(item => item.ExternalId, externalId)
                    .SetProperty(item => item.Status, MessageStatus.Sent),
                cancellationToken);

    public Task MarkFailedAsync(Guid messageId, CancellationToken cancellationToken) =>
        context.Messages
            .Where(message => message.Id == messageId && message.Status == MessageStatus.Queued)
            .ExecuteUpdateAsync(message => message.SetProperty(item => item.Status, MessageStatus.Failed), cancellationToken);

    public Task<int> FailPendingRepliesAsync(Guid conversationId, CancellationToken cancellationToken) =>
        context.Messages
            .Where(message => message.ConversationId == conversationId
                && message.Author == MessageAuthor.Ai
                && message.Type == MessageType.Text
                && message.Status == MessageStatus.Queued)
            .ExecuteUpdateAsync(message => message.SetProperty(item => item.Status, MessageStatus.Failed), cancellationToken);

    public void Add(Handoff handoff) => context.Handoffs.Add(handoff);

    public void Add(AiRun run) => context.AiRuns.Add(run);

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

    /// <summary>Na mesma ordem do recebimento, primeiro o corretor e depois o cliente, para um não travar o outro.</summary>
    private async Task LockContactAsync(Guid contactId, CancellationToken cancellationToken)
    {
        await context.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM broker WHERE id = (SELECT broker_id FROM contact WHERE id = {contactId}) FOR NO KEY UPDATE",
            cancellationToken);
        await context.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM contact WHERE id = {contactId} FOR UPDATE", cancellationToken);
    }

    private async Task<ConversationTarget> FindOrCreateTargetAsync(
        Guid contactId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var conversation = await FindAsync(contactId, cancellationToken);

        if (conversation is null)
        {
            conversation = new Conversation { ContactId = contactId, CreatedAt = now };
            context.Conversations.Add(conversation);
            await context.SaveChangesAsync(cancellationToken);
        }

        return await TargetOf(conversation.Id).SingleAsync(cancellationToken);
    }

    private IQueryable<ConversationTarget> TargetOf(Guid conversationId) =>
        from conversation in context.Conversations
        join contact in context.Contacts on conversation.ContactId equals contact.Id
        join broker in context.Users on contact.BrokerId equals broker.Id
        where conversation.Id == conversationId
        select new ConversationTarget(
            contact,
            conversation,
            broker.WhatsAppPhoneNumberId,
            !context.AiSettings.Any(settings => settings.BrokerId == broker.Id && !settings.IsEnabled));
}
