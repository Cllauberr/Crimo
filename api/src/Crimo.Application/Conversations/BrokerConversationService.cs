using Crimo.Application.Contacts;
using Crimo.Application.Jobs;
using Crimo.Domain.Audit;
using Crimo.Domain.Conversations;

namespace Crimo.Application.Conversations;

/// <summary>O corretor responde, assume e devolve a conversa (RF-006 e RF-007).</summary>
public class BrokerConversationService(
    IContactRepository contacts,
    IConversationRepository conversations,
    IJobQueue jobs,
    MessageSender sender,
    TimeProvider clock)
{
    /// <summary>Mensagens recentes em que se procura o que falta enviar.</summary>
    private const int RecentLimit = 50;

    public async Task<BrokerActionResult> ChangeControlAsync(
        Guid brokerId, Guid contactId, bool giveToAi, CancellationToken cancellationToken)
    {
        var (target, failure) = await LockAsync(brokerId, contactId, cancellationToken);

        if (target is null)
        {
            return failure!;
        }

        if (giveToAi)
        {
            if (target.Conversation.ReturnToAi(clock.GetUtcNow()))
            {
                await CloseHandoffAsync(target, AuditAction.ReturnedToAi, cancellationToken);
            }
        }
        else
        {
            await TakeOverAsync(target, cancellationToken);
        }

        await SaveAsync(cancellationToken);
        return new BrokerActionResult.ControlChanged(
            target.Conversation, await conversations.FindOpenHandoffAsync(target.Conversation.Id, cancellationToken));
    }

    /// <summary>Responder assume a conversa. O envio acontece em segundo plano, com novas tentativas.</summary>
    public async Task<BrokerActionResult> SendAsync(
        Guid brokerId, Guid contactId, string text, CancellationToken cancellationToken)
    {
        var (target, failure) = await LockAsync(brokerId, contactId, cancellationToken);

        if (target is null)
        {
            return failure!;
        }

        var now = clock.GetUtcNow();

        if (!target.Conversation.IsWindowOpen(now))
        {
            return new BrokerActionResult.WindowClosed();
        }

        await TakeOverAsync(target, cancellationToken);
        target.Contact.RegisterMessage(now);
        var message = new Message
        {
            ConversationId = target.Conversation.Id,
            Author = MessageAuthor.Broker,
            Type = MessageType.Text,
            Body = text,
            Status = MessageStatus.Queued,
            SentAt = now,
            CreatedAt = now,
        };
        conversations.Add(message);
        jobs.Add(SendMessageJob.Type, new SendMessageJob(target.Conversation.Id, message.Id), now);
        await SaveAsync(cancellationToken);
        return new BrokerActionResult.MessageQueued(message);
    }

    /// <summary>Envia tudo o que o corretor escreveu e ainda não saiu, na ordem, mesmo que o trabalho seja da última.</summary>
    public async Task DeliverAsync(SendMessageJob job, CancellationToken cancellationToken)
    {
        var history = await conversations.ListRecentAsync(job.ConversationId, RecentLimit, cancellationToken);

        foreach (var message in history.Where(message => message.IsPending(MessageAuthor.Broker)))
        {
            if (await conversations.FindTargetAsync(job.ConversationId, cancellationToken) is not { } target)
            {
                return;
            }

            if (target.Conversation.IsWindowOpen(clock.GetUtcNow()))
            {
                await sender.SendAsync(target, message, cancellationToken);
            }
            else
            {
                await conversations.MarkFailedAsync(message.Id, cancellationToken);
            }
        }
    }

    /// <summary>A mensagem aparece como não enviada, e o corretor decide o que fazer.</summary>
    public Task GiveUpAsync(SendMessageJob job, CancellationToken cancellationToken) =>
        conversations.MarkFailedAsync(job.MessageId, cancellationToken);

    private async Task<(ConversationTarget? Target, BrokerActionResult? Failure)> LockAsync(
        Guid brokerId, Guid contactId, CancellationToken cancellationToken)
    {
        if (!await contacts.ExistsAsync(brokerId, contactId, cancellationToken))
        {
            return (null, new BrokerActionResult.NotFound());
        }

        return await conversations.FindIdAsync(contactId, cancellationToken) is { } conversationId
            && await conversations.LockTargetAsync(conversationId, cancellationToken) is { } target
                ? (target, null)
                : (null, new BrokerActionResult.NoConversation());
    }

    private async Task TakeOverAsync(ConversationTarget target, CancellationToken cancellationToken)
    {
        if (target.Conversation.TakeOver())
        {
            // Uma resposta da IA que ainda não saiu interromperia o corretor.
            await conversations.FailPendingRepliesAsync(target.Conversation.Id, cancellationToken);
            await CloseHandoffAsync(target, AuditAction.TakenOver, cancellationToken);
        }
    }

    private async Task CloseHandoffAsync(ConversationTarget target, AuditAction action, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        (await conversations.FindOpenHandoffAsync(target.Conversation.Id, cancellationToken))?.Resolve(now);
        conversations.Add(new AuditEntry
        {
            BrokerId = target.Contact.BrokerId,
            Actor = AuditActor.Broker,
            Action = action,
            Entity = nameof(Conversation),
            EntityId = target.Conversation.Id,
            OccurredAt = now,
        });
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        await conversations.SaveAsync(cancellationToken);
        await conversations.CommitAsync(cancellationToken);
    }
}
