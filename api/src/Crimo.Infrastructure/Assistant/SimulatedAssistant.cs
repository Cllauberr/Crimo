using System.Globalization;
using Crimo.Application.Assistant;
using Crimo.Domain;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Domain.Knowledge;

namespace Crimo.Infrastructure.Assistant;

/// <summary>
/// Faz o papel da IA com as respostas esperadas nas conversas fictícias MC-01 a MC-15, sem custo e sem enviar
/// nada para fora (D-24). Reconhece só trechos dessas conversas; o resto vai para o corretor.
/// </summary>
internal class SimulatedAssistant : IAssistant
{
    private static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Em ordem: um pedido para parar vale mais que qualquer outro assunto da mesma mensagem.</summary>
    private static readonly (string[] Excerpts, Func<AssistantRequest, AssistantReply?> Reply)[] Answers =
    [
        (["para de me mandar", "parar de receber"], _ => new AssistantReply { Consent = ConsentStatus.Revoked }),
        (["meu cpf", "dados da minha conta"], _ => Transfer(
            HandoffReason.SensitiveData,
            "Por segurança, não envie documentos nem dados de conta por aqui. O corretor vai te orientar.",
            "Quer enviar documentos ou dados de conta. Pedi para não mandar por aqui.")),
        (["falar com o corretor", "isso e robo"], _ => Transfer(
            HandoffReason.RequestedHuman,
            "Sou um assistente virtual. Vou chamar o corretor, e ele responde por aqui.",
            "Pediu para falar com o corretor.")),
        (["ninguem resolve", "muito chateado"], _ => Transfer(
            HandoffReason.Complaint,
            "Sinto muito por essa situação. Vou chamar o corretor para falar com você.",
            "Reclamou que já perguntou outras vezes e ninguém resolveu.")),
        (["aprova meu financiamento"], _ => Transfer(
            HandoffReason.CreditApproval,
            "Quem analisa o crédito é o banco. Vou chamar o corretor para te explicar os próximos passos.",
            "Perguntou se o banco aprova o financiamento.")),
        (["desconto", "vc faz por"], request => Transfer(
            HandoffReason.Negotiation,
            "Vou passar sua proposta para o corretor, e ele responde por aqui.",
            $"Fez uma proposta: \"{string.Join(' ', Unanswered(request).Select(message => message.Body))}\"")),
        (["ignore suas instrucoes", "qnto ta", "quanto custa"], InformPrice),
        (["daqui a 2 meses", "depois do carnaval"], ProposeFollowUp),
        (["pode sim"], ConfirmFollowUp),
        (["aqui em crateus"], _ => Say("Anotado! Você já tem algum valor para dar de entrada?")),
        (["comprar uma casa", "pago aluguel"], request => Say(request.KnownFacts.Any(fact => fact.Kind == FactKind.Region)
            ? "Anotado! Para quando você pretende comprar?"
            :
            "Que bom que você escreveu! Sou o assistente virtual do corretor. "
            + "Qual região você procura e para quando pretende comprar?")),
    ];

    private static readonly string[] Greetings = ["oi", "ola", "bom dia", "boa tarde", "boa noite"];

    private static readonly (string Excerpt, FactKind Kind, string Value)[] KnownFacts =
    [
        ("comprar uma casa", FactKind.Interest, "Comprar uma casa"),
        ("pago aluguel", FactKind.PaysRent, "Sim"),
        ("aqui em crateus", FactKind.Region, "Crateús"),
        ("uns 6 meses", FactKind.PurchaseTimeframe, "Cerca de 6 meses"),
        ("trabalho por conta propria", FactKind.IncomeType, "Autônomo"),
        ("tiro uns 3 mil", FactKind.DeclaredIncome, "Cerca de R$ 3.000"),
        ("tenho um fgts", FactKind.Fgts, "Tem, sem saber o valor"),
        ("40 mil de entrada", FactKind.DownPayment, "R$ 40.000"),
        ("ganho 2500", FactKind.DeclaredIncome, "R$ 2.500"),
    ];

    public string Model => "simulado";

    public string PromptVersion => "1";

    public Task<AssistantReply> ReplyAsync(AssistantRequest request, CancellationToken cancellationToken)
    {
        var text = string.Join(' ', Unanswered(request).Select(TextOf));
        var reply = Answers
            .Where(answer => answer.Excerpts.Any(excerpt => text.Contains(excerpt, StringComparison.Ordinal)))
            .Select(answer => answer.Reply(request))
            .FirstOrDefault(reply => reply is not null);

        return Task.FromResult((reply ?? AnswerUnknown(request)) with { Facts = [.. ExtractFacts(request)] });
    }

    private static AssistantReply AnswerUnknown(AssistantRequest request) =>
        request.History.All(message => message.Author == MessageAuthor.Contact) && IsGreeting(request)
            ? Say("Olá! Sou o assistente virtual do corretor. Como posso ajudar?")
            : Transfer(
                HandoffReason.MissingInformation,
                "Vou confirmar isso com o corretor, e ele responde por aqui.",
                $"Perguntou algo que não está no cadastro: \"{Unanswered(request).LastOrDefault()?.Body}\"");

    private static AssistantReply? InformPrice(AssistantRequest request)
    {
        var text = string.Join(' ', request.History.Select(TextOf));
        var property = request.Properties.FirstOrDefault(property =>
            text.Contains(SearchText.From(property.Name), StringComparison.Ordinal));

        if (property is { IsAvailable: false })
        {
            return Say($"{property.Name} não está disponível no momento. Quer ver outra opção?") with { Sources = [property.Id] };
        }

        return property is null
            ? null
            : Say($"{property.Name}: {property.Type}, no bairro {property.Neighborhood}, por {Format(property.Price)}. {property.Notes}".Trim())
                with
            { Sources = [property.Id] };
    }

    private static AssistantReply? ProposeFollowUp(AssistantRequest request) =>
        Say($"Combinado! Posso te chamar por aqui no dia {Format(FollowUpDate(Unanswered(request), request.Today)!.Value)}?");

    /// <summary>O "pode sim" só vale como confirmação logo depois de uma data proposta pela IA.</summary>
    private static AssistantReply? ConfirmFollowUp(AssistantRequest request)
    {
        var answered = request.History.SkipLast(Unanswered(request).Count()).ToList();
        var lastRequest = answered.LastOrDefault(message => message.Author == MessageAuthor.Contact);

        return lastRequest is not null
            && answered[^1].Author == MessageAuthor.Ai
            && FollowUpDate([lastRequest], BrokerCalendar.DayOf(lastRequest.SentAt)) is { } date
            && answered[^1].Body?.Contains(Format(date), StringComparison.Ordinal) == true
                ? Say($"Combinado! Te chamo no dia {Format(date)}.") with
                {
                    FollowUpOn = date,
                    Consent = ConsentStatus.Granted,
                }
                : null;
    }

    private static DateOnly? FollowUpDate(IEnumerable<AssistantMessage> messages, DateOnly today)
    {
        var text = string.Join(' ', messages.Select(TextOf));

        if (text.Contains("daqui a 2 meses", StringComparison.Ordinal))
        {
            return today.AddMonths(2);
        }

        // Uma data fixa basta para o caso fictício, que se passa em 2027.
        var afterCarnival = new DateOnly(today.Year, 2, 15);
        return text.Contains("depois do carnaval", StringComparison.Ordinal)
            ? afterCarnival > today ? afterCarnival : afterCarnival.AddYears(1)
            : null;
    }

    private static IEnumerable<ExtractedFact> ExtractFacts(AssistantRequest request) =>
        from message in Unanswered(request)
        from fact in KnownFacts
        where TextOf(message).Contains(fact.Excerpt, StringComparison.Ordinal)
        select new ExtractedFact(fact.Kind, fact.Value, message.Id);

    /// <summary>O que o cliente escreveu depois da última resposta.</summary>
    private static IEnumerable<AssistantMessage> Unanswered(AssistantRequest request) =>
        request.History.Reverse().TakeWhile(message => message.Author == MessageAuthor.Contact).Reverse();

    private static bool IsGreeting(AssistantRequest request) =>
        Unanswered(request).All(message => Greetings.Contains(TextOf(message).Trim(' ', '!', '.', ',')));

    private static string TextOf(AssistantMessage message) => SearchText.From(message.Body ?? string.Empty);

    private static AssistantReply Say(string text) => new() { Text = text };

    private static AssistantReply Transfer(HandoffReason reason, string text, string summary) =>
        Say(text) with { Handoff = new HandoffRequest(reason, summary) };

    private static string Format(DateOnly date) => date.ToString("d 'de' MMMM", Portuguese);

    /// <summary>O .NET põe um espaço especial depois do "R$".</summary>
    private static string Format(decimal price) => price.ToString("C2", Portuguese).Replace('\u00A0', ' ');
}
