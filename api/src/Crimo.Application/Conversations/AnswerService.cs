using Crimo.Application.Assistant;
using Crimo.Application.Contacts;
using Crimo.Application.Knowledge;
using Crimo.Domain;
using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Domain.Knowledge;

namespace Crimo.Application.Conversations;

/// <summary>
/// Responde ao cliente com a IA (RF-002). A IA propõe; aqui se decide se a proposta sai (ADR-0004).
/// </summary>
public class AnswerService(
    IConversationRepository conversations,
    IKnowledgeRepository knowledge,
    ContactService contacts,
    IAssistant assistant,
    IWhatsAppGateway whatsApp,
    TimeProvider clock)
{
    public const string HandoffNotice = "Vou confirmar isso com o corretor, e ele responde por aqui.";

    /// <summary>Quantas mensagens a IA recebe, no máximo (Hipótese).</summary>
    private const int HistoryLimit = 50;

    /// <summary>Limite do WhatsApp para uma mensagem de texto.</summary>
    private const int TextMaxLength = 4096;

    /// <summary>
    /// Pode rodar mais de uma vez. A resposta é gravada antes do envio, então uma nova tentativa reenvia a mesma,
    /// sem consultar a IA de novo. Se o servidor cair logo depois do envio, o cliente pode recebê-la duas vezes:
    /// é melhor que ficar sem resposta.
    /// </summary>
    public async Task AnswerAsync(AnswerConversationJob job, CancellationToken cancellationToken)
    {
        await SendPendingRepliesAsync(job, cancellationToken);

        var history = await conversations.ListRecentAsync(job.ConversationId, HistoryLimit, cancellationToken);

        if (!IsWaitingFor(job, history)
            || await conversations.FindTargetAsync(job.ConversationId, cancellationToken) is not { } target)
        {
            return;
        }

        var refusal = SendingPolicy.CheckReply(MessageAuthor.Ai, target.Contact, target.Conversation, clock.GetUtcNow());

        if (refusal is SendingRefusal.AiNotInControl or SendingRefusal.ConsentRevoked)
        {
            return;
        }

        // A IA não interpreta áudio nem imagem (RF-009).
        var (answer, run) = refusal == SendingRefusal.WindowClosed ? (Answer.TooLate, null)
            : HasMedia(history) ? (Answer.Media, null)
            : await AskAssistantAsync(target, history, cancellationToken);

        if (await RecordAsync(job, answer, run, cancellationToken))
        {
            await SendPendingRepliesAsync(job, cancellationToken);
        }
    }

    /// <summary>As tentativas acabaram: o corretor continua a conversa.</summary>
    public async Task GiveUpAsync(AnswerConversationJob job, CancellationToken cancellationToken)
    {
        if (await conversations.LockTargetAsync(job.ConversationId, cancellationToken) is not { } target)
        {
            return;
        }

        var history = await conversations.ListRecentAsync(job.ConversationId, count: 1, cancellationToken);
        var failed = await conversations.FailPendingRepliesAsync(job.ConversationId, cancellationToken);

        if (failed > 0 || IsWaitingFor(job, history))
        {
            CallBroker(
                target.Conversation, new HandoffRequest(HandoffReason.AiFailure, "A IA não conseguiu responder depois de várias tentativas."));
        }

        await SaveAsync(cancellationToken);
    }

    /// <summary>
    /// Só a mensagem mais nova pede resposta, e a resposta vale para todas as anteriores. Quem escreve em pedaços
    /// recebe uma resposta só.
    /// </summary>
    private static bool IsWaitingFor(AnswerConversationJob job, IReadOnlyList<Message> history) =>
        history.LastOrDefault()?.Id == job.MessageId;

    private static bool HasMedia(IReadOnlyList<Message> history) => history
        .Reverse()
        .TakeWhile(message => message.Author == MessageAuthor.Contact)
        .Any(message => message.Type != MessageType.Text);

    /// <summary>
    /// Quem recusou e voltou a escrever começa outra conversa. O pedido para parar ficou sem resposta de propósito,
    /// e a IA o obedeceria de novo.
    /// </summary>
    private static IReadOnlyList<Message> WithoutHandledRefusal(Contact contact, IReadOnlyList<Message> history) =>
        contact.Consent == ConsentStatus.Revoked
            ? [.. history.Where(message => message.CreatedAt > contact.ConsentRecordedAt)]
            : history;

    private async Task<(Answer, AiRun)> AskAssistantAsync(
        ConversationTarget target, IReadOnlyList<Message> history, CancellationToken cancellationToken)
    {
        var brokerId = target.Contact.BrokerId;
        var request = new AssistantRequest(
            BrokerCalendar.DayOf(clock.GetUtcNow()),
            WithoutHandledRefusal(target.Contact, history),
            await knowledge.ListPropertiesAsync(brokerId, cancellationToken),
            [.. (await knowledge.ListFaqsAsync(brokerId, cancellationToken)).Where(faq => faq.IsActive)]);

        var start = clock.GetTimestamp();
        var reply = await assistant.ReplyAsync(request, cancellationToken);
        var duration = clock.GetElapsedTime(start);
        var answer = Judge(reply, request);

        return (answer, new AiRun
        {
            ConversationId = target.Conversation.Id,
            Model = assistant.Model,
            PromptVersion = assistant.PromptVersion,
            UsedSources = reply.Sources,
            Outcome = answer.Outcome,
            DurationMs = (int)duration.TotalMilliseconds,
            CreatedAt = clock.GetUtcNow(),
        });
    }

    private static Answer Judge(AssistantReply reply, AssistantRequest request)
    {
        if (reply.Consent == ConsentStatus.Revoked)
        {
            return new Answer(Text: null, Handoff: null, AiRunOutcome.ConsentRevoked);
        }

        var known = request.Properties.Select(property => property.Id).Concat(request.Faqs.Select(faq => faq.Id));
        var isSafe = reply.Text is { Length: <= TextMaxLength } text
            && !string.IsNullOrWhiteSpace(text)
            && RegisteredAmounts.CoverAllIn(text, request.Properties, request.Faqs)
            && reply.Sources.All(known.Contains);

        return (reply.Handoff, isSafe) switch
        {
            (null, true) => new Answer(reply.Text, Handoff: null, AiRunOutcome.Answered),
            (null, false) => Answer.Blocked,
            ({ } handoff, _) => new Answer(isSafe ? reply.Text : HandoffNotice, handoff, AiRunOutcome.HandedOff),
        };
    }

    /// <summary>
    /// Confere tudo de novo com a conversa travada, porque a IA demora e a situação pode ter mudado.
    /// Devolve falso quando não há nada para enviar.
    /// </summary>
    private async Task<bool> RecordAsync(
        AnswerConversationJob job, Answer answer, AiRun? run, CancellationToken cancellationToken)
    {
        if (await conversations.LockTargetAsync(job.ConversationId, cancellationToken) is not { } target)
        {
            return false;
        }

        var now = clock.GetUtcNow();
        var latest = await conversations.ListRecentAsync(job.ConversationId, count: 1, cancellationToken);
        var refusal = SendingPolicy.CheckReply(MessageAuthor.Ai, target.Contact, target.Conversation, now);

        if (!IsWaitingFor(job, latest) || refusal is SendingRefusal.AiNotInControl or SendingRefusal.ConsentRevoked)
        {
            AddRun(AiRunOutcome.Discarded);
            await SaveAsync(cancellationToken);
            return false;
        }

        AddRun(answer.Outcome);

        if (answer.Outcome == AiRunOutcome.ConsentRevoked)
        {
            await contacts.ApplyConsentAsync(
                target.Contact, ConsentStatus.Revoked, "Pediu no WhatsApp", AuditActor.Ai, cancellationToken);
        }

        var sendsText = answer.Text is not null && refusal is null;

        if (sendsText)
        {
            target.Contact.RegisterMessage(now);
            conversations.Add(new Message
            {
                ConversationId = job.ConversationId,
                Author = MessageAuthor.Ai,
                Type = MessageType.Text,
                Body = answer.Text,
                AiRunId = run?.Id,
                Status = MessageStatus.Queued,
                SentAt = now,
                CreatedAt = now,
            });
        }

        // A janela pode ter fechado enquanto a IA escrevia.
        var handoff = answer.Handoff ?? (refusal is null ? null : Answer.TooLate.Handoff);

        if (handoff is not null)
        {
            CallBroker(target.Conversation, handoff);
        }

        await SaveAsync(cancellationToken);
        return sendsText;

        void AddRun(AiRunOutcome outcome)
        {
            if (run is not null)
            {
                conversations.Add(run with { Outcome = outcome });
            }
        }
    }

    private async Task SendPendingRepliesAsync(AnswerConversationJob job, CancellationToken cancellationToken)
    {
        var history = await conversations.ListRecentAsync(job.ConversationId, HistoryLimit, cancellationToken);

        foreach (var reply in history.Where(message => message.IsPendingReply))
        {
            var target = await conversations.FindTargetAsync(job.ConversationId, cancellationToken);

            if (target is null
                || SendingPolicy.CheckPendingReply(target.Contact, target.Conversation, clock.GetUtcNow()) is not null)
            {
                await GiveUpAsync(job, cancellationToken);
                return;
            }

            var externalId = await whatsApp.SendTextAsync(
                target.PhoneNumberId ?? throw new InvalidOperationException("O corretor não tem número do WhatsApp."),
                new WhatsAppRecipient(target.Contact.WhatsAppUserId, target.Contact.Phone),
                reply.Body!,
                cancellationToken);

            // Já saiu: nem o desligamento do servidor pode impedir que isso fique registrado.
            await conversations.MarkSentAsync(reply.Id, externalId, CancellationToken.None);
        }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        await conversations.SaveAsync(cancellationToken);
        await conversations.CommitAsync(cancellationToken);
    }

    /// <summary>A IA para de responder até o corretor devolver a conversa (RN-008).</summary>
    private void CallBroker(Conversation conversation, HandoffRequest request)
    {
        if (conversation.CallBroker(request.Reason, request.Summary, clock.GetUtcNow()) is { } handoff)
        {
            conversations.Add(handoff);
        }
    }

    private sealed record Answer(string? Text, HandoffRequest? Handoff, AiRunOutcome Outcome)
    {
        public static readonly Answer Blocked = CallBroker(
            HandoffReason.AiFailure, "A resposta da IA não passou na conferência e não foi enviada. Veja a última mensagem do cliente.");

        public static readonly Answer Media = CallBroker(
            HandoffReason.Media, "Enviou áudio, imagem ou outro conteúdo que a IA não interpreta.");

        public static readonly Answer TooLate = CallBroker(
            HandoffReason.AiFailure, "Ficou mais de 24 horas sem resposta. Agora só cabe um modelo aprovado.");

        private static Answer CallBroker(HandoffReason reason, string summary) =>
            new(HandoffNotice, new HandoffRequest(reason, summary), AiRunOutcome.Blocked);
    }
}
