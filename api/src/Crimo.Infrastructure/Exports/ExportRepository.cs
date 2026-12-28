using Crimo.Application.Exports;
using Crimo.Domain.Contacts;
using Crimo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Infrastructure.Exports;

internal class ExportRepository(CrimoDbContext context) : IExportRepository
{
    public IAsyncEnumerable<Contact> StreamContactsAsync(Guid brokerId) =>
        context.Contacts
            .AsNoTracking()
            .Where(contact => contact.BrokerId == brokerId)
            .OrderByDescending(contact => contact.Id)
            .AsAsyncEnumerable();

    // Uma consulta só: o banco ordena tudo e manda aos poucos, e todas as partes são do mesmo instante.
    public IAsyncEnumerable<HistoryItem> StreamHistoryAsync(Guid brokerId) =>
        context.Database.SqlQuery<HistoryItem>(
            $"""
            SELECT contact.id AS contact_id, contact.name AS contact_name, contact.phone_e164 AS contact_phone,
                item.occurred_at, item.kind, item.type, item.status, item.author, item.text, item.due_at
            FROM contact
            JOIN (
                SELECT conversation.contact_id, message.id, message.sent_at AS occurred_at, message.created_at,
                    {HistoryItem.Message} AS kind, message.type, message.status, message.author, message.body AS text,
                    NULL::timestamptz AS due_at
                FROM message JOIN conversation ON conversation.id = message.conversation_id
                UNION ALL
                SELECT conversation.contact_id, handoff.id, opened_at, opened_at,
                    {HistoryItem.Handoff}, NULL, CASE WHEN resolved_at IS NULL THEN 'Open' ELSE 'Resolved' END, NULL,
                    summary, NULL
                FROM handoff JOIN conversation ON conversation.id = handoff.conversation_id
                UNION ALL
                SELECT contact_id, id, created_at, created_at, {HistoryItem.Fact}, kind, status, NULL, value, NULL
                FROM contact_fact
                UNION ALL
                SELECT contact_id, id, recorded_at, recorded_at, {HistoryItem.Consent}, NULL, status, NULL, origin, NULL
                FROM consent_record
                UNION ALL
                SELECT contact_id, id, changed_at, changed_at,
                    {HistoryItem.StageChange}, from_stage, to_stage, changed_by, NULL, NULL
                FROM stage_change
                UNION ALL
                SELECT contact_id, id, created_at, created_at,
                    {HistoryItem.NextAction}, type, status, created_by, note, due_at
                FROM next_action
            ) AS item ON item.contact_id = contact.id
            WHERE contact.broker_id = {brokerId} AND contact.erased_at IS NULL
            ORDER BY contact.id DESC, item.occurred_at, item.created_at, item.id
            """)
            .AsAsyncEnumerable();
}
