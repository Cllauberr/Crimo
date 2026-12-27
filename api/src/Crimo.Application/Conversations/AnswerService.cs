using Crimo.Application.Assistant;
using Crimo.Application.Contacts;
using Crimo.Application.Jobs;
using Crimo.Application.Knowledge;
using Crimo.Application.Notifications;
using Crimo.Application.Spending;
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
    IContactRepository contactRepository,
    ContactService contacts,
    NextActionService nextActions,
    FactService facts,
    IAssistant assistant,
    MessageSender sender,
    SpendingService spending,
    IJobQueue jobs,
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

        var history = await ListHistoryAsync(job, cancellationToken);

        if (await conversations.FindTargetAsync(job.ConversationId, cancellationToken) is not { } target
            || !IsStillUseful(job, target, history, out var refusal))
        {
            return;
        }

        if (!target.IsAiEnabled)
        {
            await RecordAsync(job, Answer.TurnedOff, run: null, cancellationToken);
            return;
        }

        if (await spending.IsLimitReachedAsync(target.Contact.BrokerId, cancellationToken))
        {
            await RecordAsync(job, Answer.OverLimit, run: null, cancellationToken);
            return;
        }

        var unanswered = Unanswered(job, target, history);
        var hasText = unanswered.Any(message => !string.IsNullOrWhiteSpace(message.Body));

        // Com o corretor no comando, a IA ainda lê: guarda os fatos e obedece ao pedido para parar (MC-16).
        if (refusal == SendingRefusal.AiNotInControl && !hasText)
        {
            return;
        }

        var (answer, run) = hasText
            ? await AskAssistantAsync(target, history, unanswered, cancellationToken)
            : (Answer.Media, null);

        // Fora da janela não dá para responder, e a IA não interpreta áudio nem imagem (RF-009). Nos dois casos ela
        // ainda lê o texto, porque um pedido para parar vale sempre.
        if (answer.Outcome != AiRunOutcome.ConsentRevoked)
        {
            answer = refusal == SendingRefusal.WindowClosed ? Answer.TooLate with { Facts = answer.Facts }
                : unanswered.Any(message => message.Type != MessageType.Text) ? WithMedia(answer)
                : answer;
        }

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

        var history = await ListHistoryAsync(job, cancellationToken);
        var failed = await conversations.FailPendingRepliesAsync(job.ConversationId, cancellationToken);

        if (failed > 0 || history.LastOrDefault()?.Id == job.MessageId)
        {
            CallBroker(target.Conversation, target.IsAiEnabled ? Answer.Failed : Answer.TurnedOff.Handoff!);
        }

        await SaveAsync(cancellationToken);
    }

    /// <summary>
    /// Só a mensagem mais nova do cliente pede resposta, e a resposta vale para todas as anteriores. Quem escreve em
    /// pedaços recebe uma resposta só. Se o corretor já respondeu, a IA ainda lê enquanto ele está no comando.
    /// </summary>
    private bool IsStillUseful(
        AnswerConversationJob job, ConversationTarget target, IReadOnlyList<Message> history, out SendingRefusal? refusal)
    {
        refusal = null;

        if (history.LastOrDefault(message => message.Author != MessageAuthor.Broker) is not { } latest
            || latest.Id != job.MessageId)
        {
            return false;
        }

        refusal = SendingPolicy.CheckReply(
            MessageAuthor.Ai, target.Contact, target.Conversation, latest.CreatedAt, clock.GetUtcNow());

        return refusal != SendingRefusal.ConsentRevoked
            && (history[^1].Author != MessageAuthor.Broker || refusal == SendingRefusal.AiNotInControl);
    }

    /// <summary>
    /// O que o cliente escreveu depois da última resposta e ninguém tratou. A mensagem do próprio trabalho entra
    /// sempre: ela pode ter chegado no instante em que o corretor devolvia a conversa, sem que ele a visse.
    /// </summary>
    private static List<Message> Unanswered(
        AnswerConversationJob job, ConversationTarget target, IReadOnlyList<Message> history) =>
        [.. history
            .Reverse()
            .SkipWhile(message => message.Author == MessageAuthor.Broker)
            .TakeWhile(message => message.Author == MessageAuthor.Contact)
            .Where(message => message.Id == job.MessageId || !WasHandled(message, target))];

    /// <summary>
    /// O corretor cuidou dela antes de devolver a conversa, o aceite mudou depois dela, ou a IA já a leu em silêncio.
    /// </summary>
    private static bool WasHandled(Message message, ConversationTarget target) =>
        message.CreatedAt <= target.Conversation.ReturnedToAiAt
        || message.CreatedAt <= target.Contact.ConsentRecordedAt
        || (target.Conversation.Control != ConversationControl.Ai && target.Conversation.WasReadByAi(message));

    /// <summary>O que o cliente não recebeu não faz parte da conversa, nem conta como resposta.</summary>
    private async Task<IReadOnlyList<Message>> ListHistoryAsync(
        AnswerConversationJob job, CancellationToken cancellationToken) =>
        [.. (await conversations.ListRecentAsync(job.ConversationId, HistoryLimit, cancellationToken)).Where(message => message.Author == MessageAuthor.Contact || message.Status != MessageStatus.Failed)];

    /// <summary>
    /// Quem recusou e voltou a escrever começa outra conversa. O pedido para parar ficou sem resposta de propósito,
    /// e a IA o obedeceria de novo.
    /// </summary>
    private static IReadOnlyList<Message> WithoutHandledRefusal(Contact contact, IReadOnlyList<Message> history) =>
        contact.Consent == ConsentStatus.Revoked
            ? [.. history.Where(message => message.CreatedAt > contact.ConsentRecordedAt)]
            : history;

    private async Task<(Answer, AiRun)> AskAssistantAsync(
        ConversationTarget target,
        IReadOnlyList<Message> history,
        List<Message> unanswered,
        CancellationToken cancellationToken)
    {
        var brokerId = target.Contact.BrokerId;
        var request = new AssistantRequest(
            BrokerCalendar.DayOf(clock.GetUtcNow()),
            [.. WithoutHandledRefusal(target.Contact, history)
                .Select(message => AssistantMessage.From(message, needsAnswer: unanswered.Contains(message)))],
            [.. (await contactRepository.ListFactsAsync(target.Contact.Id, cancellationToken))
                .Select(fact => new KnownFact(fact.Kind, fact.Value))],
            await knowledge.ListPropertiesAsync(brokerId, cancellationToken),
            [.. (await knowledge.ListFaqsAsync(brokerId, cancellationToken)).Where(faq => faq.IsActive)]);

        var start = clock.GetTimestamp();
        var reply = await assistant.ReplyAsync(request, cancellationToken);
        var duration = clock.GetElapsedTime(start);
        await spending.RegisterAsync(brokerId, reply.Cost);
        var answer = Judge(reply, request);
        var alreadyRead = history.Where(target.Conversation.WasReadByAi).Select(message => message.Id).ToHashSet();
        answer = answer with { Facts = [.. answer.Facts.Where(fact => !alreadyRead.Contains(fact.MessageId))] };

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

    /// <summary>Se a IA também chamou o corretor, o motivo dela diz mais que a mídia.</summary>
    private static Answer WithMedia(Answer answer) => answer is { Outcome: AiRunOutcome.HandedOff, Handoff: { } handoff }
        ? answer with { Handoff = handoff with { Summary = $"Também enviou áudio, imagem ou outro conteúdo. {handoff.Summary}" } }
        : Answer.Media with { Facts = answer.Facts };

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
            && reply.Sources.All(known.Contains)
            && (reply.FollowUpOn is not { } day || IsAgreed(day, reply, request));

        var answer = (reply.Handoff, isSafe) switch
        {
            (null, true) => new Answer(reply.Text, Handoff: null, AiRunOutcome.Answered) { FollowUpOn = reply.FollowUpOn },
            (null, false) => Answer.Blocked,
            ({ } handoff, _) => isSafe
                ? new Answer(reply.Text, handoff, AiRunOutcome.HandedOff) { FollowUpOn = reply.FollowUpOn }
                : new Answer(HandoffNotice, handoff, AiRunOutcome.HandedOff),
        };

        // Fato sem uma mensagem do cliente por trás é invenção (RF-004).
        return answer with
        {
            Facts = [.. reply.Facts.Where(fact => Enum.IsDefined(fact.Kind)
                && !string.IsNullOrWhiteSpace(fact.Value)
                && request.History.Any(message => message.Id == fact.MessageId && message.Author == MessageAuthor.Contact))],
        };
    }

    /// <summary>
    /// A retomada só vale com data e aceite confirmados pelo cliente (RN-006): a data precisa estar na última
    /// mensagem que ele recebeu antes de confirmar, e também na resposta que vai sair.
    /// </summary>
    private static bool IsAgreed(DateOnly day, AssistantReply reply, AssistantRequest request) =>
        reply.Consent == ConsentStatus.Granted
        && day > request.Today
        && NextAction.IsValidDueDate(BrokerCalendar.MorningOf(day), BrokerCalendar.MorningOf(request.Today))
        && DateMention.IsIn(reply.Text, day, request.Today)
        && request.History.LastOrDefault(message => !message.NeedsAnswer) is { } proposal
        && proposal.Author != MessageAuthor.Contact
        && DateMention.IsIn(proposal.Body, day, request.Today);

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

        var history = await ListHistoryAsync(job, cancellationToken);

        if (!IsStillUseful(job, target, history, out var refusal))
        {
            AddRun(AiRunOutcome.Discarded);
            await SaveAsync(cancellationToken);
            return false;
        }

        if (!target.IsAiEnabled && answer.Outcome != AiRunOutcome.ConsentRevoked)
        {
            answer = Answer.TurnedOff with { Facts = answer.Facts };
        }

        var isReadOnly = refusal == SendingRefusal.AiNotInControl;
        AddRun(isReadOnly && answer.Outcome != AiRunOutcome.ConsentRevoked ? AiRunOutcome.ReadOnly : answer.Outcome);

        if (run is not null)
        {
            target.Conversation.RegisterReading(history.Last(message => message.Id == job.MessageId));
        }

        await facts.DeclareAsync(target.Contact.Id, answer.Facts, cancellationToken);

        if (answer.Outcome == AiRunOutcome.ConsentRevoked)
        {
            await contacts.ApplyConsentAsync(
                target.Contact, ConsentStatus.Revoked, "Pediu no WhatsApp", AuditActor.Ai, cancellationToken);
        }

        var sendsText = answer.Text is not null && refusal is null;

        if (sendsText)
        {
            if (answer.FollowUpOn is { } day)
            {
                await nextActions.AgreeFollowUpAsync(target.Contact, day, cancellationToken);
                await contacts.ApplyConsentAsync(
                    target.Contact, ConsentStatus.Granted, "Confirmou a retomada no WhatsApp", AuditActor.Ai, cancellationToken);
            }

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
        var handoff = isReadOnly ? null : answer.Handoff
            ?? (refusal is null || answer.Outcome == AiRunOutcome.ConsentRevoked ? null : Answer.TooLate.Handoff);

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

        if (!history.Any(message => message.IsPendingReply))
        {
            return;
        }

        // O cliente escreveu de novo, talvez para pedir que pare: o trabalho dessa mensagem responde a tudo. Se a
        // resposta era o aviso de transferência, o corretor já foi chamado.
        if (history[^1].Author != MessageAuthor.Ai)
        {
            await conversations.FailPendingRepliesAsync(job.ConversationId, cancellationToken);
            return;
        }

        var receivedAt = history.LastOrDefault(message => message.Author == MessageAuthor.Contact)?.CreatedAt ?? default;

        foreach (var reply in history.Where(message => message.IsPendingReply))
        {
            var target = await conversations.FindTargetAsync(job.ConversationId, cancellationToken);
            var refusal = target is null
                ? null
                : SendingPolicy.CheckPendingReply(target.Contact, target.Conversation, receivedAt, clock.GetUtcNow());

            if (refusal == SendingRefusal.ConsentRevoked)
            {
                await conversations.FailPendingRepliesAsync(job.ConversationId, cancellationToken);
                return;
            }

            if (target is null || refusal is not null || !target.IsAiEnabled)
            {
                await GiveUpAsync(job, cancellationToken);
                return;
            }

            await sender.SendAsync(target, reply, cancellationToken);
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
            NotifyHandoffJob.Schedule(jobs, handoff);
        }
    }

    private sealed record Answer(string? Text, HandoffRequest? Handoff, AiRunOutcome Outcome)
    {
        public IReadOnlyList<ExtractedFact> Facts { get; init; } = [];

        /// <summary>Data que o cliente confirmou.</summary>
        public DateOnly? FollowUpOn { get; init; }

        public static readonly Answer Blocked = CallBroker(
            HandoffReason.AiFailure, "A resposta da IA não passou na conferência e não foi enviada. Veja a última mensagem do cliente.");

        public static readonly Answer Media = CallBroker(
            HandoffReason.Media, "Enviou áudio, imagem ou outro conteúdo que a IA não interpreta.");

        public static readonly Answer TooLate = CallBroker(
            HandoffReason.AiFailure, "Ficou mais de 24 horas sem resposta. Agora só cabe um modelo aprovado.");

        /// <summary>Com a IA desligada nada sai, e a mensagem entra na lista do dia (UC-001).</summary>
        public static readonly Answer TurnedOff = new(
            Text: null, new HandoffRequest(HandoffReason.AiDisabled, "Escreveu com a IA desligada."), AiRunOutcome.Discarded);

        /// <summary>Nem o aviso ao cliente sai, porque ele também custa.</summary>
        public static readonly Answer OverLimit = new(
            Text: null,
            new HandoffRequest(
                HandoffReason.SpendLimit, "A IA parou por hoje, porque o limite de gasto do dia foi atingido."),
            AiRunOutcome.Discarded);

        public static readonly HandoffRequest Failed = new(
            HandoffReason.AiFailure, "A IA não conseguiu responder depois de várias tentativas.");

        private static Answer CallBroker(HandoffReason reason, string summary) =>
            new(HandoffNotice, new HandoffRequest(reason, summary), AiRunOutcome.Blocked);
    }
}
