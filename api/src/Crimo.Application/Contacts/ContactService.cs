using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;

namespace Crimo.Application.Contacts;

/// <summary>Cadastro e edição de cliente pelo corretor (RF-014).</summary>
public class ContactService(IContactRepository contacts, TimeProvider clock)
{
    public async Task<SaveContactResult> CreateAsync(
        Guid brokerId, string name, PhoneNumber phone, string? source, CancellationToken cancellationToken)
    {
        if (await contacts.FindIdByPhoneAsync(brokerId, phone.Value, cancellationToken) is { } existingId)
        {
            return new SaveContactResult.PhoneInUse(existingId);
        }

        var contact = Contact.Create(brokerId, name, phone, source, clock.GetUtcNow());
        contacts.Add(contact);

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

    public async Task<ContactPage> ListAsync(
        Guid brokerId, ContactFilter filter, int limit, CancellationToken cancellationToken)
    {
        // Um a mais que o pedido mostra se existe outra página.
        var found = await contacts.ListAsync(brokerId, filter, limit + 1, cancellationToken);

        return found.Count > limit
            ? new ContactPage([.. found.Take(limit)], found[limit - 1].Id)
            : new ContactPage(found, NextCursor: null);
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

        var existingId = await contacts.FindIdByPhoneAsync(contact.BrokerId, contact.Phone, cancellationToken);
        return new SaveContactResult.PhoneInUse(existingId!.Value);
    }
}
