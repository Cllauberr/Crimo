using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;

namespace Crimo.Application.Assistant;

/// <summary>O que a IA propõe. O que ela não informar fica vazio.</summary>
public record AssistantReply
{
    /// <summary>Texto para o cliente. Vazio quando o certo é não responder, como no pedido para parar.</summary>
    public string? Text { get; init; }

    public IReadOnlyList<ExtractedFact> Facts { get; init; } = [];

    /// <summary>Data que o cliente confirmou. Enquanto ela é só uma proposta, fica no texto (RN-006).</summary>
    public DateOnly? FollowUpOn { get; init; }

    /// <summary>Aceite ou recusa que o cliente acabou de dar.</summary>
    public ConsentStatus? Consent { get; init; }

    public HandoffRequest? Handoff { get; init; }

    /// <summary>Imóveis e perguntas do cadastro usados no texto (RNF-015).</summary>
    public IReadOnlyList<Guid> Sources { get; init; } = [];

    /// <summary>Quanto a consulta custou, em reais (RNF-012).</summary>
    public decimal Cost { get; init; }
}

/// <param name="MessageId">Mensagem em que o cliente disse isso (RF-004).</param>
public record ExtractedFact(FactKind Kind, string Value, Guid MessageId);

/// <param name="Summary">Suficiente para o corretor continuar sem reler tudo.</param>
public record HandoffRequest(HandoffReason Reason, string Summary);
