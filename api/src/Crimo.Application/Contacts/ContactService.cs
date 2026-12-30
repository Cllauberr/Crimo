using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;

namespace Crimo.Application.Contacts;

/// <summary>Cadastro, edição, etapa e aceite do cliente, a pedido do corretor (RF-013, RF-014 e RF-017).</summary>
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

        return await SaveAsync(contact, AuditAction.Created, cancellationToken);
    }

    public async Task<SaveContactResult> UpdateAsync(
        Guid brokerId, Guid contactId, string? name, PhoneNumber? phone, string? source, CancellationToken cancellationToken)
    {
        // Sem a trava, uma edição junto com a exclusão devolveria o nome e o telefone ao cadastro.
        var contact = await contacts.FindForUpdateAsync(brokerId, contactId, cancellationToken);

        if (contact is null)
        {
            return new SaveContactResult.NotFound();
        }

        return contact.Update(name, phone, source)
            ? await SaveAsync(contact, AuditAction.Updated, cancellationToken)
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
            return await SaveAsync(contact, AuditAction.StageChanged, cancellationToken);
        }

        return contact.LostReason == previousReason
            ? new SaveContactResult.Saved(contact)
            : await SaveAsync(contact, AuditAction.Updated, cancellationToken);
    }

    /// <summary>
    /// Não tem volta (RF-023). Fica só o registro de que houve a exclusão. Se a pessoa voltar a escrever, começa um
    /// cadastro novo. Devolve falso quando o cliente não existe.
    /// </summary>
    public async Task<bool> EraseAsync(Guid brokerId, Guid contactId, CancellationToken cancellationToken)
    {
        // O recebimento de mensagens trava só o corretor: sem isto, uma mensagem poderia entrar no meio da exclusão.
        await contacts.LockBrokerAsync(brokerId, cancellationToken);

        if (await contacts.FindForUpdateAsync(brokerId, contactId, cancellationToken) is not { } contact)
        {
            return false;
        }

        var now = clock.GetUtcNow();
        await contacts.DeleteHistoryAsync(contactId, cancellationToken);
        contact.Erase(now);
        contacts.Add(new AuditEntry
        {
            BrokerId = brokerId,
            Actor = AuditActor.Broker,
            Action = AuditAction.Erased,
            Entity = nameof(Contact),
            EntityId = contactId,
            OccurredAt = now,
        });
        await contacts.TrySaveAsync(cancellationToken);
        return true;
    }

    /// <summary>A recusa cancela as retomadas; as tarefas do corretor continuam (RN-005).</summary>
    public async Task<SaveContactResult> RegisterConsentAsync(
        Guid brokerId, Guid contactId, ConsentStatus status, string origin, CancellationToken cancellationToken)
    {
        var contact = await contacts.FindForUpdateAsync(brokerId, contactId, cancellationToken);

        if (contact is null)
        {
            return new SaveContactResult.NotFound();
        }

        await ApplyConsentAsync(contact, status, origin, AuditActor.Broker, cancellationToken);
        await contacts.TrySaveAsync(cancellationToken);
        return new SaveContactResult.Saved(contact);
    }

    /// <summary>Não grava: entra junto com o que quem chama estiver gravando, com o cliente já travado.</summary>
    public async Task ApplyConsentAsync(
        Contact contact, ConsentStatus status, string origin, AuditActor actor, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        contacts.Add(contact.RegisterConsent(status, origin, now));
        contacts.Add(new AuditEntry
        {
            BrokerId = contact.BrokerId,
            Actor = actor,
            Action = AuditAction.ConsentRegistered,
            Entity = nameof(Contact),
            EntityId = contact.Id,
            OccurredAt = now,
        });

        if (status == ConsentStatus.Revoked)
        {
            await CancelFollowUpsAsync(contact, now, cancellationToken);
        }
        else
        {
            await EnsureNextActionAsync(contact, now, cancellationToken);
        }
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

    private async Task CancelFollowUpsAsync(Contact contact, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var actions = await contacts.ListActionsAsync(contact.Id, cancellationToken);

        foreach (var action in actions.Where(action =>
            action is { Type: NextActionType.FollowUp, Status: NextActionStatus.Pending }))
        {
            action.Update(dueAt: null, note: null, NextActionStatus.Canceled);
            contacts.Add(new AuditEntry
            {
                BrokerId = contact.BrokerId,
                Actor = AuditActor.System,
                Action = AuditAction.Updated,
                Entity = nameof(NextAction),
                EntityId = action.Id,
                OccurredAt = now,
            });
        }
    }

    /// <summary>
    /// Quem volta de Venda concluída, Perdido ou recusa, ou acabou de ser retomado, pode não ter mais nada pendente
    /// (RN-002). Não grava.
    /// </summary>
    public async Task EnsureNextActionAsync(Contact contact, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (contact.IsActive && !await contacts.HasPendingActionAsync(contact.Id, cancellationToken))
        {
            contacts.Add(NextAction.CreateDefault(contact.Id, now));
        }
    }

    private async Task<SaveContactResult> SaveAsync(Contact contact, AuditAction action, CancellationToken cancellationToken)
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
