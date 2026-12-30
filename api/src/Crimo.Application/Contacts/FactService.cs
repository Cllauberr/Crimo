using Crimo.Application.Assistant;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;

namespace Crimo.Application.Contacts;

/// <summary>Dados de qualificação ditos na conversa (RF-004) e corrigidos pelo corretor (RF-016).</summary>
public class FactService(IContactRepository contacts, TimeProvider clock)
{
    /// <summary>Não grava: entra junto com o que quem chama estiver gravando, com o cliente já travado.</summary>
    public async Task DeclareAsync(
        Guid contactId, IReadOnlyList<ExtractedFact> extracted, CancellationToken cancellationToken)
    {
        if (extracted.Count == 0)
        {
            return;
        }

        var sheet = new FactSheet(contactId, await contacts.ListFactsAsync(contactId, cancellationToken));

        foreach (var (kind, value, messageId) in extracted)
        {
            if (sheet.Declare(kind, value, messageId, clock.GetUtcNow()) is { } fact)
            {
                contacts.Add(fact);
            }
        }
    }

    public async Task<ConfirmFactResult> ConfirmAsync(
        Guid brokerId, Guid contactId, Guid factId, string value, CancellationToken cancellationToken)
    {
        if (await contacts.FindForUpdateAsync(brokerId, contactId, cancellationToken) is null
            || !await contacts.HasFactAsync(contactId, factId, cancellationToken))
        {
            return new ConfirmFactResult.NotFound();
        }

        var current = await contacts.ListFactsAsync(contactId, cancellationToken);
        var now = clock.GetUtcNow();

        if (new FactSheet(contactId, current).Confirm(factId, value, now) is not { } confirmed)
        {
            return new ConfirmFactResult.Superseded();
        }

        if (confirmed.Id != factId)
        {
            contacts.Add(confirmed);
        }

        contacts.Add(new AuditEntry
        {
            BrokerId = brokerId,
            Actor = AuditActor.Broker,
            Action = AuditAction.Confirmed,
            Entity = nameof(ContactFact),
            EntityId = confirmed.Id,
            OccurredAt = now,
        });
        await contacts.TrySaveAsync(cancellationToken);
        return new ConfirmFactResult.Saved(confirmed);
    }
}
