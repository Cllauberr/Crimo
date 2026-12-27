using Crimo.Application.Contacts;
using Crimo.Application.Conversations;
using Crimo.Application.Jobs;
using Crimo.Application.Spending;
using Crimo.Domain;
using Crimo.Domain.Audit;
using Crimo.Domain.Reactivation;

namespace Crimo.Application.Reactivation;

/// <summary>Retoma um lote de clientes antigos que o corretor escolheu (RF-012, RN-004, RN-005 e RN-019).</summary>
public class ReactivationBatchService(
    IReactivationRepository repository,
    IContactRepository contacts,
    IConversationRepository conversations,
    TemplateService templates,
    ReactivationRules rules,
    SpendingService spending,
    IJobQueue jobs,
    TimeProvider clock)
{
    private const string MissingTemplate = "Falta um modelo aprovado pelo WhatsApp.";

    /// <summary>Se um dos clientes não puder receber, o lote inteiro não começa, e o corretor escolhe de novo.</summary>
    public async Task<StartBatchResult> StartAsync(
        Guid brokerId, IReadOnlyCollection<Guid> contactIds, CancellationToken cancellationToken)
    {
        // Dois toques no botão: o segundo espera e já não encontra os clientes na lista.
        await contacts.LockBrokerAsync(brokerId, cancellationToken);
        var now = clock.GetUtcNow();
        var ids = contactIds.Distinct().ToList();
        var found = await repository.FindAsync(brokerId, rules.QuietSince(now), ids, cancellationToken);

        if (found.Count < ids.Count)
        {
            return new StartBatchResult.Refused(
                "Há cliente que não está mais na lista de antigos.",
                [.. ids.Except(found.Select(item => item.Target.Contact.Id))]);
        }

        var blocked = found
            .Select(item => (item.Target.Contact.Id, Obstacle: item.FindObstacle()))
            .Where(item => item.Obstacle is not null)
            .ToList();

        if (blocked.Count > 0)
        {
            var reason = blocked[0].Obstacle!;
            return new StartBatchResult.Refused(
                reason, [.. blocked.Where(item => item.Obstacle == reason).Select(item => item.Id)]);
        }

        // O lote inteiro seria pulado, um cliente por vez.
        if (await spending.IsLimitReachedAsync(brokerId, cancellationToken))
        {
            return new StartBatchResult.Refused(SpendingService.LimitReached, []);
        }

        if (await templates.FindApprovedAsync(found[0].Target, MessageTemplate.Reactivation, cancellationToken) is null)
        {
            return new StartBatchResult.Refused(MissingTemplate, []);
        }

        var batch = new ReactivationBatch { BrokerId = brokerId, CreatedAt = now };
        repository.Add(batch);
        var start = BrokerCalendar.NextSendingTime(now);

        foreach (var (position, contactId) in ids.Index())
        {
            var item = new ReactivationItem { BatchId = batch.Id, ContactId = contactId };
            repository.Add(item);
            jobs.Add(ReactivationJob.Type, new ReactivationJob(item.Id), start + (position * ReactivationBatch.Interval));
        }

        conversations.Add(new AuditEntry
        {
            BrokerId = brokerId,
            Actor = AuditActor.Broker,
            Action = "BatchStarted",
            Entity = nameof(ReactivationBatch),
            EntityId = batch.Id,
            OccurredAt = now,
        });
        await SaveAsync(cancellationToken);

        return new StartBatchResult.Started(batch);
    }

    /// <summary>Confere tudo de novo: muita coisa muda entre o começo do lote e a vez deste cliente.</summary>
    public async Task SendAsync(Guid itemId, CancellationToken cancellationToken)
    {
        if (await LockAsync(itemId, cancellationToken) is not var (batch, item, target))
        {
            return;
        }

        var now = clock.GetUtcNow();

        if (batch.InterruptedAt is null
            && await repository.CountRefusalsAsync(batch, cancellationToken) >= ReactivationBatch.MaxRefusals)
        {
            batch.Interrupt(now);
        }

        if (batch.InterruptedAt is not null)
        {
            item.Skip("O lote parou, porque outros clientes pediram para não receber mensagens.");
        }
        else if (target.Contact.LastMessageAt > batch.CreatedAt)
        {
            item.Skip("Já voltou a conversar.");
        }
        else if (await templates.FindObstacleAsync(target, MessageTemplate.Reactivation, cancellationToken) is { } obstacle)
        {
            item.Skip(obstacle);
        }
        else if (await FindTurnAsync(batch, now, cancellationToken) is var turn && turn > now)
        {
            jobs.Add(ReactivationJob.Type, new ReactivationJob(itemId), turn);
        }
        else if (await templates.FindApprovedAsync(target, MessageTemplate.Reactivation, cancellationToken) is { } template)
        {
            item.Start(templates.Queue(target, template));
        }
        else
        {
            item.Skip(MissingTemplate);
        }

        await SaveAsync(cancellationToken);
    }

    public async Task GiveUpAsync(Guid itemId, CancellationToken cancellationToken)
    {
        if (await LockAsync(itemId, cancellationToken) is var (_, item, _))
        {
            item.Skip("O sistema falhou.");
            await SaveAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Quando a próxima mensagem pode sair. Os que passaram das 20 h, ou esperaram com o servidor parado, chegam
    /// juntos, e um minuto entre eles ainda dá tempo de o lote parar.
    /// </summary>
    private async Task<DateTimeOffset> FindTurnAsync(
        ReactivationBatch batch, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var latest = await repository.FindLatestStartAsync(batch.BrokerId, cancellationToken);
        var turn = latest + ReactivationBatch.Interval is { } next && next > now ? next : now;
        return BrokerCalendar.NextSendingTime(turn);
    }

    /// <summary>Vazio quando este cliente já foi tratado.</summary>
    private async Task<(ReactivationBatch Batch, ReactivationItem Item, ConversationTarget Target)?> LockAsync(
        Guid itemId, CancellationToken cancellationToken)
    {
        if (await repository.FindWaitingContactAsync(itemId, cancellationToken) is not { } contactId
            || await conversations.LockContactTargetAsync(contactId, clock.GetUtcNow(), cancellationToken) is not { } target
            || await repository.FindWaitingAsync(itemId, cancellationToken) is not var (batch, item))
        {
            return null;
        }

        return (batch, item, target);
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        await conversations.SaveAsync(cancellationToken);
        await conversations.CommitAsync(cancellationToken);
    }
}
