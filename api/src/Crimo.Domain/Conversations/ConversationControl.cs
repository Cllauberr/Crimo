namespace Crimo.Domain.Conversations;

/// <summary>Quem responde ao cliente. Só um por vez (RN-008).</summary>
public enum ConversationControl
{
    Ai,
    WaitingBroker,
    Broker,
}
