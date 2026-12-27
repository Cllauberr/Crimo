using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;

namespace Crimo.Application.Contacts;

/// <summary>Tarefas e retomadas do cliente, a pedido do corretor (RF-010 e RF-018).</summary>
public class NextActionService(IContactRepository contacts, TimeProvider clock)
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

        return await SaveAsync(brokerId, action, "Created", cancellationToken);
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

        return await SaveAsync(brokerId, action, "Updated", cancellationToken);
    }

    private async Task<SaveNextActionResult> SaveAsync(
        Guid brokerId, NextAction action, string auditAction, CancellationToken cancellationToken)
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
