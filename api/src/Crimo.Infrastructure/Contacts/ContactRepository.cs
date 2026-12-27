using Crimo.Application.Contacts;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Reactivation;
using Crimo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Crimo.Infrastructure.Contacts;

internal class ContactRepository(CrimoDbContext context) : IContactRepository
{
    /// <summary>Com menos dígitos, a busca por telefone traria quase todo mundo.</summary>
    private const int MinimumPhoneDigits = 3;

    public Task<Contact?> FindAsync(Guid brokerId, Guid contactId, CancellationToken cancellationToken) =>
        context.Contacts.SingleOrDefaultAsync(
            contact => contact.BrokerId == brokerId && contact.Id == contactId, cancellationToken);

    public Task<bool> ExistsAsync(Guid brokerId, Guid contactId, CancellationToken cancellationToken) =>
        context.Contacts.AnyAsync(contact => contact.BrokerId == brokerId && contact.Id == contactId, cancellationToken);

    public async Task<Contact?> FindForUpdateAsync(Guid brokerId, Guid contactId, CancellationToken cancellationToken)
    {
        if (context.Database.CurrentTransaction is null)
        {
            await context.Database.BeginTransactionAsync(cancellationToken);
        }

        var found = await context.Contacts
            .FromSql($"SELECT * FROM contact WHERE broker_id = {brokerId} AND id = {contactId} FOR UPDATE")
            .ToListAsync(cancellationToken);

        return found.SingleOrDefault();
    }

    public Task<Guid?> FindIdByPhoneAsync(Guid brokerId, string phone, CancellationToken cancellationToken) =>
        context.Contacts
            .Where(contact => contact.BrokerId == brokerId && contact.Phone == phone)
            .Select(contact => (Guid?)contact.Id)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task LockBrokerAsync(Guid brokerId, CancellationToken cancellationToken)
    {
        await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM broker WHERE id = {brokerId} FOR NO KEY UPDATE", cancellationToken);
    }

    public async Task<IReadOnlySet<string>> FindUsedPhonesAsync(
        Guid brokerId, IReadOnlyCollection<string> phones, CancellationToken cancellationToken) =>
        await context.Contacts
            .Where(contact => contact.BrokerId == brokerId && phones.Contains(contact.Phone!))
            .Select(contact => contact.Phone!)
            .ToHashSetAsync(cancellationToken);

    public Task<Guid?> FindContactIdOfActionAsync(Guid brokerId, Guid actionId, CancellationToken cancellationToken) =>
        context.NextActions
            .Where(action => action.Id == actionId
                && context.Contacts.Any(contact => contact.Id == action.ContactId && contact.BrokerId == brokerId))
            .Select(action => (Guid?)action.ContactId)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<NextAction>> ListActionsAsync(Guid contactId, CancellationToken cancellationToken) =>
        await context.NextActions
            .Where(action => action.ContactId == contactId)
            .OrderBy(action => action.Status != NextActionStatus.Pending)
            .ThenBy(action => action.DueAt)
            .ToListAsync(cancellationToken);

    public async Task<bool> HasPendingActionAsync(Guid contactId, CancellationToken cancellationToken)
    {
        await context.NextActions.Where(action => action.ContactId == contactId).LoadAsync(cancellationToken);
        return context.NextActions.Local.Any(action =>
            action.ContactId == contactId && action.Status == NextActionStatus.Pending);
    }

    public async Task<IReadOnlyList<ContactFact>> ListFactsAsync(Guid contactId, CancellationToken cancellationToken) =>
        await context.ContactFacts
            .Where(fact => fact.ContactId == contactId && fact.Status != FactStatus.Superseded)
            .OrderBy(fact => fact.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task<bool> HasFactAsync(Guid contactId, Guid factId, CancellationToken cancellationToken) =>
        context.ContactFacts.AnyAsync(fact => fact.Id == factId && fact.ContactId == contactId, cancellationToken);

    public async Task<IReadOnlyList<DueAction>> ListDueActionsAsync(
        Guid brokerId, DateTimeOffset before, CancellationToken cancellationToken) =>
        await (
            from action in context.NextActions
            join contact in context.Contacts on action.ContactId equals contact.Id
            where contact.BrokerId == brokerId && action.Status == NextActionStatus.Pending && action.DueAt < before
            orderby action.DueAt, action.Id
            select new DueAction(contact, action))
        .AsNoTracking()
        .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Contact>> ListAsync(
        Guid brokerId, ContactFilter filter, int count, CancellationToken cancellationToken)
    {
        var query = context.Contacts.AsNoTracking().Where(contact => contact.BrokerId == brokerId);

        if (filter.Stage is { } stage)
        {
            query = query.Where(contact => contact.Stage == stage);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var name = SearchText.From(filter.Search.Trim());
            var digits = string.Concat(filter.Search.Where(char.IsAsciiDigit));
            var searchPhone = digits.Length >= MinimumPhoneDigits;

            // Um número completo é encontrado mesmo escrito de outro jeito, como no cadastro.
            var fullPhone = PhoneNumber.TryParse(filter.Search, out var phone) ? phone.Value : null;

            query = query.Where(contact =>
                contact.SearchName!.Contains(name)
                || (searchPhone && contact.Phone!.Contains(digits))
                || (fullPhone != null && contact.Phone == fullPhone));
        }

        if (filter.After is { } after)
        {
            query = query.Where(contact => contact.Id.CompareTo(after) < 0);
        }

        // O id é UUID versão 7: a ordem dele é a ordem de criação.
        return await query.OrderByDescending(contact => contact.Id).Take(count).ToListAsync(cancellationToken);
    }

    public void Add(Contact contact) => context.Contacts.Add(contact);

    public void Add(NextAction action) => context.NextActions.Add(action);

    public void Add(ContactFact fact) => context.ContactFacts.Add(fact);

    public void Add(ConsentRecord record) => context.ConsentRecords.Add(record);

    public void Add(StageChange change) => context.StageChanges.Add(change);

    public void Add(AuditEntry entry) => context.AuditEntries.Add(entry);

    public async Task DeleteHistoryAsync(Guid contactId, CancellationToken cancellationToken)
    {
        // Cada trabalho guarda o id daquilo de que cuida. O que já está rodando fica de fora: esperar por ele travaria
        // os dois, e ele mesmo não vai encontrar o que fazer.
        await context.Database.ExecuteSqlAsync(
            $"""
            WITH owned AS (
                SELECT id FROM conversation WHERE contact_id = {contactId}
                UNION ALL
                SELECT handoff.id FROM handoff
                    JOIN conversation ON conversation.id = handoff.conversation_id
                    WHERE conversation.contact_id = {contactId}
                UNION ALL
                SELECT id FROM next_action WHERE contact_id = {contactId}
                UNION ALL
                SELECT id FROM reactivation_item WHERE contact_id = {contactId}
            )
            DELETE FROM job WHERE id IN (
                SELECT id FROM job
                WHERE status = 'Pending' AND coalesce(
                    payload ->> 'conversationId',
                    payload ->> 'handoffId',
                    payload ->> 'actionId',
                    payload ->> 'itemId') IN (SELECT id::text FROM owned)
                FOR UPDATE SKIP LOCKED)
            """,
            cancellationToken);

        // Os fatos apontam para as mensagens, e por isso saem antes. A conversa leva junto tudo o que é dela.
        await context.ContactFacts.Where(fact => fact.ContactId == contactId).ExecuteDeleteAsync(cancellationToken);
        await context.Conversations.Where(item => item.ContactId == contactId).ExecuteDeleteAsync(cancellationToken);
        await context.ConsentRecords.Where(record => record.ContactId == contactId).ExecuteDeleteAsync(cancellationToken);
        await context.NextActions.Where(action => action.ContactId == contactId).ExecuteDeleteAsync(cancellationToken);
        await context.StageChanges.Where(change => change.ContactId == contactId).ExecuteDeleteAsync(cancellationToken);
        await context.ReactivationItems
            .Where(item => item.ContactId == contactId && item.Status == ReactivationItemStatus.Waiting)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);

            if (context.Database.CurrentTransaction is { } transaction)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: ContactConfiguration.UniquePhoneIndex,
        })
        {
            context.ChangeTracker.Clear();
            return false;
        }
    }
}
