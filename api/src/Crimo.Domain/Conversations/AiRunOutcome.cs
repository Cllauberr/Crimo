namespace Crimo.Domain.Conversations;

public enum AiRunOutcome
{
    Answered,

    /// <summary>A IA pediu o corretor.</summary>
    HandedOff,

    /// <summary>A resposta não passou na conferência do código, e a conversa foi para o corretor.</summary>
    Blocked,

    /// <summary>O cliente pediu para parar, e nada foi enviado.</summary>
    ConsentRevoked,

    /// <summary>O corretor está no comando: a IA só leu, para guardar os fatos (MC-16).</summary>
    ReadOnly,

    /// <summary>A situação mudou enquanto a IA escrevia, e a resposta não valia mais.</summary>
    Discarded,
}
