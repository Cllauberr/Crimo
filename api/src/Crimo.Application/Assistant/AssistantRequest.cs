using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Domain.Knowledge;

namespace Crimo.Application.Assistant;

/// <summary>Tudo o que a IA recebe. Nome, telefone e códigos do cliente no WhatsApp ficam de fora.</summary>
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
    IReadOnlyList<Faq> Faqs);

/// <param name="Id">Identificador nosso, que a IA devolve como origem de cada fato.</param>
public record AssistantMessage(Guid Id, MessageAuthor Author, string? Body, DateTimeOffset SentAt)
{
    public static AssistantMessage From(Message message) => new(message.Id, message.Author, message.Body, message.SentAt);
}

public record KnownFact(FactKind Kind, string Value);
