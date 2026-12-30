using Crimo.Application.Jobs;
using Crimo.Application.Spending;
using Crimo.Domain;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;

namespace Crimo.Application.Conversations;

/// <summary>Mensagem por iniciativa do sistema: só modelo aprovado, para quem aceitou (RN-004, RN-005 e RN-019).</summary>
public class TemplateService(
    IConversationRepository conversations,
    IWhatsAppGateway whatsApp,
    MessageSender sender,
    SpendingService spending,
    IJobQueue jobs,
    TimeProvider clock)
{
    public const string MissingNumber = "Falta ligar o número do WhatsApp.";
    public const string MissingTemplate = "Falta um modelo aprovado pelo WhatsApp.";

    /// <summary>Quantos modelos seguidos sem resposta. Hipótese, até a Q-23.</summary>
    private const int MaxUnanswered = 2;

    /// <summary>Quantas mensagens olhar para saber se o cliente voltou a escrever.</summary>
    private const int RecentLimit = 20;

    /// <summary>Por que o sistema não pode enviar agora, em palavras para o corretor. Vazio quando pode.</summary>
    public async Task<string?> FindObstacleAsync(
        ConversationTarget target, string templateName, CancellationToken cancellationToken) =>
        FindObstacle(
            target,
            templateName,
            await conversations.CountUnansweredTemplatesAsync(target.Conversation.Id, cancellationToken))
        ?? await FindSpendObstacleAsync(target, cancellationToken);

    /// <param name="unanswered">Modelos seguidos que o cliente não respondeu.</param>
    public static string? FindObstacle(ConversationTarget target, string templateName, int unanswered) =>
        FindObstacle(target, templateName)
        ?? (unanswered >= MaxUnanswered ? "Já não respondeu às últimas mensagens." : null);

    /// <summary>Vazio quando o modelo não está aprovado.</summary>
    public async Task<MessageTemplate?> FindApprovedAsync(
        string phoneNumberId, string name, CancellationToken cancellationToken) =>
        (await whatsApp.ListApprovedTemplatesAsync(phoneNumberId, cancellationToken))
            .FirstOrDefault(template => template.Name == name);

    /// <summary>Não grava: entra junto com o que quem chama estiver gravando, com o cliente já travado. Devolve o id da mensagem.</summary>
    public Guid Queue(ConversationTarget target, MessageTemplate template)
    {
        var now = clock.GetUtcNow();
        var message = new Message
        {
            ConversationId = target.Conversation.Id,
            Author = MessageAuthor.Ai,
            Type = MessageType.Template,
            Body = template.Body,
            TemplateName = template.Name,
            Status = MessageStatus.Queued,
            SentAt = now,
            CreatedAt = now,
        };
        target.Contact.RegisterMessage(now);
        conversations.Add(message);
        jobs.Add(SendTemplateJob.Type, new SendTemplateJob(target.Conversation.Id, message.Id), now);
        return message.Id;
    }

    /// <summary>Confere tudo de novo antes de sair: o cliente pode ter recusado enquanto a mensagem esperava (T-07).</summary>
    public async Task DeliverAsync(SendTemplateJob job, CancellationToken cancellationToken)
    {
        if (await conversations.FindMessageAsync(job.MessageId, cancellationToken) is not { Status: MessageStatus.Queued } message
            || await conversations.FindTargetAsync(job.ConversationId, cancellationToken) is not { } target)
        {
            return;
        }

        var found = FindObstacle(target, message.TemplateName!) ?? await FindSpendObstacleAsync(target, cancellationToken);

        if (found is { } obstacle)
        {
            await GiveUpAsync(job, obstacle, cancellationToken);
            return;
        }

        var recent = await conversations.ListRecentAsync(job.ConversationId, RecentLimit, cancellationToken);

        if (recent.Any(item => item.Author == MessageAuthor.Contact && item.CreatedAt > message.CreatedAt))
        {
            // O cliente já voltou a conversar, e o modelo atravessaria a conversa.
            await conversations.MarkFailedAsync(message.Id, cancellationToken);
            return;
        }

        // O servidor pode ter parado, ou as novas tentativas podem ter passado do horário (RN-019).
        if (BrokerCalendar.NextSendingTime(clock.GetUtcNow()) is var opening && opening > clock.GetUtcNow())
        {
            await PostponeAsync(job, opening, cancellationToken);
            return;
        }

        await sender.SendAsync(target, message, cancellationToken);
    }

    /// <summary>A mensagem aparece como não enviada, e o corretor recebe uma tarefa.</summary>
    public async Task GiveUpAsync(SendTemplateJob job, string reason, CancellationToken cancellationToken)
    {
        if (await conversations.LockTargetAsync(job.ConversationId, cancellationToken) is not { } target
            || await conversations.FindMessageAsync(job.MessageId, cancellationToken) is not { Status: MessageStatus.Queued })
        {
            return;
        }

        await conversations.MarkFailedAsync(job.MessageId, cancellationToken);

        // Quem recusou não deve ser procurado, nem pelo corretor.
        if (target.Contact.Consent != ConsentStatus.Revoked)
        {
            var now = clock.GetUtcNow();
            conversations.Add(NextAction.Create(
                target.Contact.Id, NextActionType.BrokerTask, now, NoteFor(reason), AuditActor.System, now));
        }

        await conversations.SaveAsync(cancellationToken);
        await conversations.CommitAsync(cancellationToken);
    }

    private async Task<string?> FindSpendObstacleAsync(ConversationTarget target, CancellationToken cancellationToken) =>
        await spending.IsLimitReachedAsync(target.Contact.BrokerId, cancellationToken) ? SpendingService.LimitReached : null;

    private async Task PostponeAsync(SendTemplateJob job, DateTimeOffset runAt, CancellationToken cancellationToken)
    {
        if (await conversations.LockTargetAsync(job.ConversationId, cancellationToken) is null)
        {
            return;
        }

        jobs.Add(SendTemplateJob.Type, job, runAt);
        await conversations.SaveAsync(cancellationToken);
        await conversations.CommitAsync(cancellationToken);
    }

    public static string NoteFor(string reason) => $"Retomar a conversa: a mensagem automática não saiu. {reason}";

    private static string? FindObstacle(ConversationTarget target, string templateName)
    {
        if (!target.IsAiEnabled)
        {
            return "A IA está desligada.";
        }

        if (target.PhoneNumberId is null)
        {
            return MissingNumber;
        }

        if (target.Contact.Stage == Stage.Won)
        {
            return "O cliente está em Venda concluída.";
        }

        // Hipótese: quem desistiu só recebe mensagem quando o corretor o escolhe na lista de clientes antigos.
        if (target.Contact.Stage == Stage.Lost && templateName == MessageTemplate.FollowUp)
        {
            return "O cliente está em Perdido.";
        }

        return SendingPolicy.CheckTemplate(MessageAuthor.Ai, target.Contact, target.Conversation) switch
        {
            null when target.Contact is { Phone: null, WhatsAppUserId: null } => "Falta o telefone.",
            null => null,
            SendingRefusal.AiNotInControl => "A conversa está com você.",
            SendingRefusal.ConsentRevoked => "O cliente pediu para não receber mensagens.",
            _ => "Falta registrar o aceite.",
        };
    }
}
