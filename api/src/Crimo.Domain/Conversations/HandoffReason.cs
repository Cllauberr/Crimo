namespace Crimo.Domain.Conversations;

/// <summary>Por que a IA parou e chamou o corretor (L-05 a L-07).</summary>
public enum HandoffReason
{
    RequestedHuman,
    Negotiation,
    CreditApproval,
    Complaint,
    SensitiveData,

    /// <summary>O que o cliente perguntou não está no cadastro.</summary>
    MissingInformation,

    /// <summary>Áudio, imagem ou outro conteúdo que a IA não interpreta (RF-009).</summary>
    Media,
    AiFailure,
    SpendLimit,

    /// <summary>O corretor desligou a IA, e o cliente escreveu (RF-007).</summary>
    AiDisabled,
}
