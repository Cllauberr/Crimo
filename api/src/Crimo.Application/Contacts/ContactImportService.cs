using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;

namespace Crimo.Application.Contacts;

public record ImportedContact(string Name, PhoneNumber Phone, string? Source);

/// <summary>Traz a lista de clientes antigos do corretor, todos sem aceite registrado (RF-020).</summary>
public class ContactImportService(IContactRepository contacts, TimeProvider clock)
{
    /// <summary>Quem já tem cadastro fica como está. Devolve quantos entraram.</summary>
    public async Task<int> ImportAsync(
        Guid brokerId, IReadOnlyList<ImportedContact> list, CancellationToken cancellationToken)
    {
        // O mesmo telefone repetido na lista vale uma vez, com o primeiro nome.
        var unique = list.DistinctBy(item => item.Phone).ToList();
        var phones = unique.ConvertAll(item => item.Phone.Value);
        await contacts.LockBrokerAsync(brokerId, cancellationToken);

        while (true)
        {
            var used = await contacts.FindUsedPhonesAsync(brokerId, phones, cancellationToken);
            var fresh = unique.FindAll(item => !used.Contains(item.Phone.Value));
            Add(brokerId, fresh);

            // Falso quando um destes telefones foi cadastrado à mão neste instante: agora ele aparece na busca.
            if (await contacts.TrySaveAsync(cancellationToken))
            {
                return fresh.Count;
            }
        }
    }

    private void Add(Guid brokerId, List<ImportedContact> list)
    {
        var now = clock.GetUtcNow();

        foreach (var (position, item) in list.Index())
        {
            var contact = Contact.Create(
                brokerId, item.Name, item.Phone, string.IsNullOrWhiteSpace(item.Source) ? Contact.ImportSource : item.Source, now, isImported: true);
            contacts.Add(contact);
            contacts.Add(NextAction.CreateImported(contact.Id, position, now));
            contacts.Add(new AuditEntry
            {
                BrokerId = brokerId,
                Actor = AuditActor.Broker,
                Action = AuditAction.Imported,
                Entity = nameof(Contact),
                EntityId = contact.Id,
                OccurredAt = now,
            });
        }
    }
}
