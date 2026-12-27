using Crimo.Domain.Conversations;
using Crimo.Domain.Knowledge;

namespace Crimo.Application.Assistant;

/// <summary>Tudo o que a IA recebe. Nome, telefone e códigos do cliente ficam de fora.</summary>
/// <param name="Today">Data no fuso do corretor, para entender "daqui a 2 meses".</param>
/// <param name="History">Da mensagem mais antiga para a mais nova.</param>
/// <param name="Properties">Todo o cadastro. Imóvel indisponível não é oferecido (RN-001).</param>
/// <param name="Faqs">Só as perguntas ativas.</param>
public record AssistantRequest(
    DateOnly Today, IReadOnlyList<Message> History, IReadOnlyList<Property> Properties, IReadOnlyList<Faq> Faqs);
