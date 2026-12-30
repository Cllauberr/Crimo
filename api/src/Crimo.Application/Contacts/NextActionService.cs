using Crimo.Application.Jobs;
using Crimo.Domain;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;

namespace Crimo.Application.Contacts;

/// <summary>Tarefas e retomadas do cliente, a pedido do corretor (RF-010 e RF-018).</summary>
public class NextActionService(IContactRepository contacts, IJobQueue jobs, TimeProvider clock)
{
    public async Task<SaveNextActionResult> CreateAsync(
        Guid brokerId, Guid contactId, NextActionType type, DateTimeOffset dueAt, string? note, CancellationToken cancellationToken)
    {
        // A trava impede que uma recusa registrada ao mesmo tempo deixe a retomada para trás.
        var contact = await contacts.FindForUpdateAsync(brokerId, contactId, cancellationToken);

        if (contact is null)
        {
            return new SaveNextActionResult.NotFound();
        }

        if (type == NextActionType.FollowUp && contact.Consent == ConsentStatus.Revoked)
        {
            return new SaveNextActionResult.ConsentRevoked();
        }

        var action = NextAction.Create(contactId, type, dueAt, note, AuditActor.Broker, clock.GetUtcNow());
        contacts.Add(action);
        FollowUpJob.Schedule(jobs, action);

        return await SaveAsync(brokerId, action, AuditAction.Created, cancellationToken);
    }

    public async Task<SaveNextActionResult> UpdateAsync(
        Guid brokerId,
        Guid actionId,
        DateTimeOffset? dueAt,
        string? note,
        NextActionStatus? status,
        CancellationToken cancellationToken)
    {
        // A trava no cliente impede que dois pedidos encerrem, ao mesmo tempo, as duas últimas ações.
        if (await contacts.FindContactIdOfActionAsync(brokerId, actionId, cancellationToken) is not { } contactId
            || await contacts.FindForUpdateAsync(brokerId, contactId, cancellationToken) is not { } contact)
        {
            return new SaveNextActionResult.NotFound();
        }

        var actions = await contacts.ListActionsAsync(contactId, cancellationToken);
        var action = actions.Single(action => action.Id == actionId);
        var wasPending = action.Status == NextActionStatus.Pending;

        if (!action.Update(dueAt, note, status))
        {
            return new SaveNextActionResult.Saved(action);
        }

        if (!wasPending)
        {
            return new SaveNextActionResult.AlreadyClosed();
        }

        if (contact.IsActive && actions.All(action => action.Status != NextActionStatus.Pending))
        {
            return new SaveNextActionResult.IsTheOnlyOne();
        }

        if (dueAt is not null)
        {
            FollowUpJob.Schedule(jobs, action);
        }

        return await SaveAsync(brokerId, action, AuditAction.Updated, cancellationToken);
    }

    /// <summary>
    /// Marca a retomada que o cliente combinou com a IA (RF-010). Se já havia uma combinada assim, só a data muda.
    /// Não grava: entra junto com o que quem chama estiver gravando, com o cliente já travado.
    /// </summary>
    public async Task AgreeFollowUpAsync(Contact contact, DateOnly day, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var dueAt = BrokerCalendar.MorningOf(day);
        var current = (await contacts.ListActionsAsync(contact.Id, cancellationToken)).FirstOrDefault(action =>
            action is { Type: NextActionType.FollowUp, Status: NextActionStatus.Pending, CreatedBy: AuditActor.Ai });
        var action = current
            ?? NextAction.Create(contact.Id, NextActionType.FollowUp, dueAt, note: null, AuditActor.Ai, now);

        if (current is null)
        {
            contacts.Add(action);
        }
        else if (!current.Update(dueAt, note: null, status: null))
        {
            return;
        }

        FollowUpJob.Schedule(jobs, action);
        contacts.Add(new AuditEntry
        {
            BrokerId = contact.BrokerId,
            Actor = AuditActor.Ai,
            Action = current is null ? AuditAction.Created : AuditAction.Updated,
            Entity = nameof(NextAction),
            EntityId = action.Id,
            OccurredAt = now,
        });
    }

    private async Task<SaveNextActionResult> SaveAsync(
        Guid brokerId, NextAction action, AuditAction auditAction, CancellationToken cancellationToken)
    {
        contacts.Add(new AuditEntry
        {
            BrokerId = brokerId,
            Actor = AuditActor.Broker,
            Action = auditAction,
            Entity = nameof(NextAction),
            EntityId = action.Id,
            OccurredAt = clock.GetUtcNow(),
        });
        await contacts.TrySaveAsync(cancellationToken);

        return new SaveNextActionResult.Saved(action);
    }
}
