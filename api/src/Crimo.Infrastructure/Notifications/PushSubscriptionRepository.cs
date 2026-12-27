using Crimo.Application.Notifications;
using Crimo.Domain.Notifications;
using Crimo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Infrastructure.Notifications;

internal class PushSubscriptionRepository(CrimoDbContext context) : IPushSubscriptionRepository
{
    public Task SaveAsync(PushSubscription subscription, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO push_subscription (id, broker_id, endpoint, p256dh, auth, created_at)
            VALUES ({subscription.Id}, {subscription.BrokerId}, {subscription.Endpoint}, {subscription.P256dh},
                {subscription.Auth}, {subscription.CreatedAt})
            ON CONFLICT (endpoint) DO UPDATE
            SET broker_id = excluded.broker_id, p256dh = excluded.p256dh, auth = excluded.auth
            """,
            cancellationToken);

    public async Task<IReadOnlyList<PushSubscription>> ListAsync(Guid brokerId, CancellationToken cancellationToken) =>
        await context.PushSubscriptions.AsNoTracking()
            .Where(subscription => subscription.BrokerId == brokerId)
            .OrderBy(subscription => subscription.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task DeleteAsync(Guid subscriptionId, CancellationToken cancellationToken) =>
        context.PushSubscriptions
            .Where(subscription => subscription.Id == subscriptionId)
            .ExecuteDeleteAsync(cancellationToken);

    public Task<OpenHandoff?> FindOpenHandoffAsync(Guid handoffId, CancellationToken cancellationToken) => (
        from handoff in context.Handoffs
        join conversation in context.Conversations on handoff.ConversationId equals conversation.Id
        join contact in context.Contacts on conversation.ContactId equals contact.Id
        where handoff.Id == handoffId && handoff.ResolvedAt == null
        select new OpenHandoff(contact.BrokerId, contact.Id)).SingleOrDefaultAsync(cancellationToken);
}
