using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Domain.Knowledge;

namespace Crimo.Application.Assistant;

/// <summary>Tudo o que a IA recebe. Nome, telefone e códigos do cliente no WhatsApp ficam de fora.</summary>
/// <remarks>
/// O que o cliente escreveu só entra aqui com os números de documento, cartão e conta escondidos (RN-010). A máscara
/// fica neste ponto para valer para qualquer <see cref="IAssistant"/>.
/// </remarks>
/// <param name="Today">Data no fuso do corretor, para entender "daqui a 2 meses".</param>
/// <param name="History">Da mensagem mais antiga para a mais nova.</param>
/// <param name="KnownFacts">O que o cliente já respondeu, para não perguntar de novo (RF-003).</param>
/// <param name="Properties">Todo o cadastro. Imóvel indisponível não é oferecido (RN-001).</param>
/// <param name="Faqs">Só as perguntas ativas.</param>
public record AssistantRequest(
    DateOnly Today,
    IReadOnlyList<AssistantMessage> History,
    IReadOnlyList<KnownFact> KnownFacts,
    IReadOnlyList<Property> Properties,
    IReadOnlyList<Faq> Faqs)
{
    /// <summary>Quantas mensagens anteriores dizem do que trata um número mandado sozinho (Hipótese).</summary>
    private const int EarlierMessages = 2;

    public IReadOnlyList<AssistantMessage> History { get; init => field = Mask(value); } = Mask(History);

    public IReadOnlyList<KnownFact> KnownFacts { get; init => field = Mask(value); } = Mask(KnownFacts);

    private static IReadOnlyList<AssistantMessage> Mask(IReadOnlyList<AssistantMessage> history) =>
        [.. history.Select((message, index) => message.Body is null ? message : message with
        {
            Body = SensitiveNumbers.Mask(
                message.Body,
                string.Join('\n', history.Take(index).TakeLast(EarlierMessages).Select(earlier => earlier.Body))),
        })];

    private static IReadOnlyList<KnownFact> Mask(IReadOnlyList<KnownFact> facts) =>
        [.. facts.Select(fact => fact with { Value = SensitiveNumbers.Mask(fact.Value) })];
}

/// <param name="Id">Identificador nosso, que a IA devolve como origem de cada fato.</param>
/// <param name="NeedsAnswer">Falso no que já foi respondido ou tratado pelo corretor: serve só de contexto.</param>
public record AssistantMessage(Guid Id, MessageAuthor Author, string? Body, DateTimeOffset SentAt, bool NeedsAnswer)
{
    public static AssistantMessage From(Message message, bool needsAnswer) =>
        new(message.Id, message.Author, message.Body, message.SentAt, needsAnswer);
}

public record KnownFact(FactKind Kind, string Value);
