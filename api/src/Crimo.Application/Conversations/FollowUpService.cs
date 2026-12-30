using Crimo.Application.Contacts;
using Crimo.Application.Jobs;
using Crimo.Domain;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;

namespace Crimo.Application.Conversations;

/// <summary>Na data marcada, retoma a conversa ou passa a tarefa ao corretor (RF-011).</summary>
public class FollowUpService(
    IConversationRepository conversations,
    ContactService contacts,
    TemplateService templates,
    IJobQueue jobs,
    TimeProvider clock)
{
    /// <summary>Se o cliente escreveu há pouco, a IA ainda está respondendo, e o modelo atravessaria a conversa.</summary>
    private static readonly TimeSpan AnswerTime = TimeSpan.FromMinutes(10);

    public async Task StartAsync(Guid actionId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();

        if (await conversations.LockActionTargetAsync(actionId, now, cancellationToken) is not var (target, action)
            || !IsDue(action, now))
        {
            return;
        }

        if (await templates.FindObstacleAsync(target, MessageTemplate.FollowUp, cancellationToken) is { } obstacle)
        {
            HandToBroker(target.Contact, action, obstacle, now);
        }
        else if (await FindWaitAsync(target, now, cancellationToken) is { } waitUntil)
        {
            jobs.Add(FollowUpJob.Type, new FollowUpJob(actionId), waitUntil);
        }
        else if (await templates.FindApprovedAsync(target.PhoneNumberId!, MessageTemplate.FollowUp, cancellationToken) is { } template)
        {
            templates.Queue(target, template);
            action.Update(dueAt: null, note: null, NextActionStatus.Done);
            Audit(target.Contact, action, now);
            await contacts.EnsureNextActionAsync(target.Contact, now, cancellationToken);
        }
        else
        {
            HandToBroker(target.Contact, action, "Falta um modelo aprovado pelo WhatsApp.", now);
        }

        await SaveAsync(cancellationToken);
    }

    public async Task GiveUpAsync(Guid actionId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();

        if (await conversations.LockActionTargetAsync(actionId, now, cancellationToken) is var (target, action)
            && IsDue(action, now))
        {
            HandToBroker(target.Contact, action, "O sistema falhou.", now);
            await SaveAsync(cancellationToken);
        }
    }

    /// <summary>Pode ter sido cancelada, concluída ou adiada depois que o trabalho foi marcado.</summary>
    private static bool IsDue(NextAction action, DateTimeOffset now) =>
        action is { Type: NextActionType.FollowUp, Status: NextActionStatus.Pending } && action.DueAt <= now;

    private async Task<DateTimeOffset?> FindWaitAsync(
        ConversationTarget target, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (BrokerCalendar.NextSendingTime(now) is var opening && opening > now)
        {
            return opening;
        }

        var latest = await conversations.ListRecentAsync(target.Conversation.Id, count: 1, cancellationToken);
        return latest is [{ Author: MessageAuthor.Contact } message] && message.CreatedAt + AnswerTime > now
            ? message.CreatedAt + AnswerTime
            : null;
    }

    private void HandToBroker(Contact contact, NextAction action, string reason, DateTimeOffset now)
    {
        action.BecomeBrokerTask(TemplateService.NoteFor(reason));
        Audit(contact, action, now);
    }

    private void Audit(Contact contact, NextAction action, DateTimeOffset now) => conversations.Add(new AuditEntry
    {
        BrokerId = contact.BrokerId,
        Actor = AuditActor.System,
        Action = AuditAction.Updated,
        Entity = nameof(NextAction),
        EntityId = action.Id,
        OccurredAt = now,
    });

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        await conversations.SaveAsync(cancellationToken);
        await conversations.CommitAsync(cancellationToken);
    }
}
