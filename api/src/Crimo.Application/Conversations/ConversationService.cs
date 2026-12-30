using Crimo.Application.Jobs;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;

namespace Crimo.Application.Conversations;

/// <summary>Recebe e lista as mensagens dos clientes (RF-001).</summary>
public class ConversationService(IConversationRepository conversations, IJobQueue jobs, TimeProvider clock)
{
    private const string WhatsAppSource = "WhatsApp";

    /// <summary>Muita gente escreve em pedaços: a IA espera um pouco para responder a tudo de uma vez (Hipótese).</summary>
    private static readonly TimeSpan AnswerDelay = TimeSpan.FromSeconds(4);

    /// <summary>Grava tudo ou nada. Repetir o mesmo lote não duplica mensagem nem cliente (RNF-001).</summary>
    public async Task<ReceiveResult> ReceiveAsync(IncomingBatch batch, CancellationToken cancellationToken)
    {
        if (await conversations.LockBrokerAsync(batch.PhoneNumberId, cancellationToken) is not { } brokerId)
        {
            return ReceiveResult.UnknownNumber;
        }

        foreach (var incoming in batch.Messages)
        {
            if (!await conversations.HasMessageAsync(incoming.ExternalId, cancellationToken))
            {
                await AddAsync(brokerId, incoming, cancellationToken);
                await conversations.SaveAsync(cancellationToken);
            }
        }

        await conversations.CommitAsync(cancellationToken);
        return ReceiveResult.Received;
    }

    /// <summary>Aviso sobre mensagem desconhecida não faz nada.</summary>
    public async Task UpdateDeliveriesAsync(IReadOnlyList<DeliveryUpdate> updates, CancellationToken cancellationToken)
    {
        foreach (var (externalId, status) in updates)
        {
            await conversations.UpdateStatusAsync(
                externalId, status, DeliveryProgress.ReplacedBy(status), cancellationToken);
        }
    }

    public async Task<MessagePage> ListMessagesAsync(
        Guid contactId, Guid? cursor, int limit, CancellationToken cancellationToken)
    {
        // Um a mais que o pedido mostra se existe outra página.
        var found = await conversations.ListMessagesAsync(contactId, cursor, limit + 1, cancellationToken);

        return found.Count > limit
            ? new MessagePage([.. found.Take(limit)], found[limit - 1].Id)
            : new MessagePage(found, NextCursor: null);
    }

    private async Task AddAsync(Guid brokerId, IncomingMessage incoming, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        // Um relógio adiantado não pode deixar a janela de 24 horas aberta por mais tempo.
        var sentAt = incoming.SentAt is { } informed && informed < now ? informed : now;

        var contact = await FindContactAsync(brokerId, incoming.Sender, cancellationToken)
            ?? CreateContact(brokerId, incoming.Sender, now);
        contact.RegisterMessage(sentAt);

        var conversation = await conversations.FindAsync(contact.Id, cancellationToken);

        if (conversation is null)
        {
            conversation = new Conversation { ContactId = contact.Id, CreatedAt = now };
            conversations.Add(conversation);
        }

        conversation.RegisterInbound(sentAt);
        var message = new Message
        {
            ConversationId = conversation.Id,
            Author = MessageAuthor.Contact,
            Type = incoming.Type,
            Body = incoming.Body,
            ExternalId = incoming.ExternalId,
            Status = MessageStatus.Received,
            SentAt = sentAt,
            CreatedAt = now,
        };
        conversations.Add(message);
        jobs.Add(AnswerConversationJob.Type, new AnswerConversationJob(conversation.Id, message.Id), now + AnswerDelay);
    }

    /// <summary>Procura pelo identificador do WhatsApp e depois pelo telefone (ADR-0008).</summary>
    private async Task<Contact?> FindContactAsync(
        Guid brokerId, WhatsAppSender sender, CancellationToken cancellationToken)
    {
        var byUserId = sender.UserId is null
            ? null
            : await conversations.FindContactByUserIdAsync(brokerId, sender.UserId, cancellationToken);
        var byPhone = sender.Phone is null
            ? null
            : await conversations.FindContactByPhoneAsync(brokerId, sender.Phone.Value, cancellationToken);
        var contact = byUserId ?? byPhone;

        // O telefone que já é de outro cadastro fica onde está.
        contact?.IdentifyOnWhatsApp(sender.UserId, byPhone is null ? sender.Phone : null, sender.Name);
        return contact;
    }

    private Contact CreateContact(Guid brokerId, WhatsAppSender sender, DateTimeOffset now)
    {
        var contact = Contact.Create(brokerId, name: null, sender.Phone, WhatsAppSource, now);
        contact.IdentifyOnWhatsApp(sender.UserId, sender.Phone, sender.Name);
        conversations.Add(contact);
        conversations.Add(NextAction.CreateDefault(contact.Id, now));
        conversations.Add(new AuditEntry
        {
            BrokerId = brokerId,
            Actor = AuditActor.System,
            Action = AuditAction.Created,
            Entity = nameof(Contact),
            EntityId = contact.Id,
            OccurredAt = now,
        });
        return contact;
    }
}
