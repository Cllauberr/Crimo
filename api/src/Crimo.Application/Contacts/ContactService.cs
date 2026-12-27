using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;

namespace Crimo.Application.Contacts;

/// <summary>Cadastro, edição e etapa do cliente, a pedido do corretor (RF-014 e RF-017).</summary>
public class ContactService(IContactRepository contacts, TimeProvider clock)
{
    public async Task<SaveContactResult> CreateAsync(
        Guid brokerId, string name, PhoneNumber phone, string? source, CancellationToken cancellationToken)
    {
        if (await contacts.FindIdByPhoneAsync(brokerId, phone.Value, cancellationToken) is { } existingId)
        {
            return new SaveContactResult.PhoneInUse(existingId);
        }

        var now = clock.GetUtcNow();
        var contact = Contact.Create(brokerId, name, phone, source, now);
        contacts.Add(contact);
        contacts.Add(NextAction.CreateDefault(contact.Id, now));

        return await SaveAsync(contact, "Created", cancellationToken);
    }

    public async Task<SaveContactResult> UpdateAsync(
        Guid brokerId, Guid contactId, string? name, PhoneNumber? phone, string? source, CancellationToken cancellationToken)
    {
        var contact = await contacts.FindAsync(brokerId, contactId, cancellationToken);

        if (contact is null)
        {
            return new SaveContactResult.NotFound();
        }

        return contact.Update(name, phone, source)
            ? await SaveAsync(contact, "Updated", cancellationToken)
            : new SaveContactResult.Saved(contact);
    }

    public async Task<SaveContactResult> ChangeStageAsync(
        Guid brokerId, Guid contactId, Stage stage, string? lostReason, CancellationToken cancellationToken)
    {
        var contact = await contacts.FindForUpdateAsync(brokerId, contactId, cancellationToken);

        if (contact is null)
        {
            return new SaveContactResult.NotFound();
        }

        var now = clock.GetUtcNow();
        var previousReason = contact.LostReason;

        if (contact.MoveTo(stage, lostReason, AuditActor.Broker, now) is { } change)
        {
            contacts.Add(change);
            await EnsureNextActionAsync(contact, now, cancellationToken);
            return await SaveAsync(contact, "StageChanged", cancellationToken);
        }

        return contact.LostReason == previousReason
            ? new SaveContactResult.Saved(contact)
            : await SaveAsync(contact, "Updated", cancellationToken);
    }

    public async Task<ContactPage> ListAsync(
        Guid brokerId, ContactFilter filter, int limit, CancellationToken cancellationToken)
    {
        // Um a mais que o pedido mostra se existe outra página.
        var found = await contacts.ListAsync(brokerId, filter, limit + 1, cancellationToken);

        return found.Count > limit
            ? new ContactPage([.. found.Take(limit)], found[limit - 1].Id)
            : new ContactPage(found, NextCursor: null);
    }

    /// <summary>Quem volta de Venda concluída ou Perdido pode não ter mais nada pendente.</summary>
    private async Task EnsureNextActionAsync(Contact contact, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!contact.IsActive)
        {
            return;
        }

        var actions = await contacts.ListActionsAsync(contact.Id, cancellationToken);

        if (actions.All(action => action.Status != NextActionStatus.Pending))
        {
            contacts.Add(NextAction.CreateDefault(contact.Id, now));
        }
    }

    private async Task<SaveContactResult> SaveAsync(Contact contact, string action, CancellationToken cancellationToken)
    {
        contacts.Add(new AuditEntry
        {
            BrokerId = contact.BrokerId,
            Actor = AuditActor.Broker,
            Action = action,
            Entity = nameof(Contact),
            EntityId = contact.Id,
            OccurredAt = clock.GetUtcNow(),
        });

        if (await contacts.TrySaveAsync(cancellationToken))
        {
            return new SaveContactResult.Saved(contact);
        }

        var existingId = await contacts.FindIdByPhoneAsync(contact.BrokerId, contact.Phone!, cancellationToken);
        return new SaveContactResult.PhoneInUse(existingId!.Value);
    }
}
