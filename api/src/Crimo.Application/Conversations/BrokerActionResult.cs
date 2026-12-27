using Crimo.Domain.Conversations;

namespace Crimo.Application.Conversations;

public abstract record BrokerActionResult
{
    public sealed record ControlChanged(Conversation Conversation, Handoff? OpenHandoff) : BrokerActionResult;

    public sealed record MessageQueued(Message Message) : BrokerActionResult;

    public sealed record NotFound : BrokerActionResult;

    /// <summary>O cliente ainda não escreveu.</summary>
    public sealed record NoConversation : BrokerActionResult;

    /// <summary>Texto livre só até 24 horas depois da última mensagem do cliente (RN-004).</summary>
    public sealed record WindowClosed : BrokerActionResult;
}
