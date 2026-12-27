namespace Crimo.Domain.Conversations;

/// <summary>Por que uma mensagem não pode sair.</summary>
public enum SendingRefusal
{
    /// <summary>O corretor responde, ou vai responder, esta conversa (RN-008).</summary>
    AiNotInControl,

    /// <summary>Passaram 24 horas da última mensagem do cliente: só modelo aprovado (RN-004).</summary>
    WindowClosed,

    /// <summary>Ninguém registrou o aceite do cliente (RN-005).</summary>
    ConsentMissing,

    /// <summary>O cliente pediu para parar (RN-005).</summary>
    ConsentRevoked,
}
