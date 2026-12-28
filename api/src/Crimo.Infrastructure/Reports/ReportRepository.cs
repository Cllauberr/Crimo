using Crimo.Application.Reports;
using Crimo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Infrastructure.Reports;

internal class ReportRepository(CrimoDbContext context) : IReportRepository
{
    // Uma consulta só: o banco faz as contas, e todos os números são do mesmo instante.
    // Só conta o que saiu de verdade (Sent, Delivered ou Read), e não o que está na fila ou falhou.
    // Cada LATERAL lê uma mensagem pelo índice da conversa. Juntar todas com todas levou mais de 30 segundos com 100 mil.
    public Task<PilotReport> GetPilotAsync(Guid brokerId, CancellationToken cancellationToken) =>
        context.Database.SqlQuery<PilotReport>(
            $"""
            WITH comeback AS (
                SELECT contact.id AS contact_id, min(reply.sent_at) AS happened_at
                FROM contact
                JOIN reactivation_item AS item ON item.contact_id = contact.id
                JOIN message AS template ON template.id = item.message_id
                    AND template.status IN ('Sent', 'Delivered', 'Read')
                CROSS JOIN LATERAL (
                    SELECT received.sent_at FROM message AS received
                    WHERE received.conversation_id = template.conversation_id AND received.author = 'Contact'
                        AND received.sent_at > template.sent_at
                        -- Quem só pediu para parar não voltou: veio uma recusa, e nada nosso saiu entre as duas.
                        AND NOT EXISTS (
                            SELECT 1 FROM consent_record AS refusal
                            WHERE refusal.contact_id = contact.id AND refusal.status = 'Revoked'
                                AND refusal.recorded_at >= received.created_at
                                AND NOT EXISTS (
                                    SELECT 1 FROM message AS ours
                                    WHERE ours.conversation_id = template.conversation_id AND ours.author <> 'Contact'
                                        AND ours.status IN ('Sent', 'Delivered', 'Read')
                                        AND ours.sent_at >= received.sent_at AND ours.sent_at < refusal.recorded_at))
                    ORDER BY received.sent_at LIMIT 1
                ) AS reply
                WHERE contact.broker_id = {brokerId} AND contact.erased_at IS NULL
                GROUP BY contact.id
            ),
            progress AS (
                SELECT stage_change.contact_id, stage_change.to_stage
                FROM stage_change
                JOIN comeback ON comeback.contact_id = stage_change.contact_id
                    AND stage_change.changed_at > comeback.happened_at
            ),
            broker_activity AS (
                SELECT occurred_at AS happened_at FROM audit_entry WHERE broker_id = {brokerId} AND actor = 'Broker'
                UNION ALL
                SELECT message.created_at
                FROM message
                JOIN conversation ON conversation.id = message.conversation_id
                JOIN contact ON contact.id = conversation.contact_id
                WHERE contact.broker_id = {brokerId} AND contact.erased_at IS NULL AND message.author = 'Broker'
            ),
            first_response AS (
                SELECT answer.sent_at - lead.sent_at AS waited
                FROM contact
                JOIN conversation ON conversation.contact_id = contact.id
                CROSS JOIN LATERAL (
                    SELECT sent_at FROM message
                    WHERE conversation_id = conversation.id AND author = 'Contact'
                    ORDER BY sent_at LIMIT 1
                ) AS lead
                CROSS JOIN LATERAL (
                    SELECT sent_at FROM message
                    WHERE conversation_id = conversation.id AND author <> 'Contact' AND type <> 'Template'
                        AND status IN ('Sent', 'Delivered', 'Read') AND sent_at >= lead.sent_at
                    ORDER BY sent_at LIMIT 1
                ) AS answer
                WHERE contact.broker_id = {brokerId} AND contact.erased_at IS NULL
                    -- Se a primeira mensagem foi nossa, o cliente é que respondeu.
                    AND NOT EXISTS (
                        SELECT 1 FROM message
                        WHERE conversation_id = conversation.id AND author <> 'Contact'
                            AND status IN ('Sent', 'Delivered', 'Read') AND sent_at < lead.sent_at)
            )
            SELECT
                (SELECT count(*) FROM comeback)::int AS reactivated_contacts,
                (SELECT count(DISTINCT contact_id) FROM progress WHERE to_stage = 'Visit')::int
                    AS visits_from_reactivation,
                (SELECT count(DISTINCT contact_id) FROM progress WHERE to_stage = 'Negotiation')::int
                    AS proposals_from_reactivation,
                (SELECT count(DISTINCT (happened_at AT TIME ZONE 'America/Fortaleza')::date) FROM broker_activity)::int
                    AS active_days,
                (SELECT percentile_cont(0.5) WITHIN GROUP (ORDER BY extract(epoch FROM waited)::float8)
                    FROM first_response) AS median_first_response_seconds
            """)
            .SingleAsync(cancellationToken);
}
