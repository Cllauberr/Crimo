namespace Crimo.Domain.Conversations;

/// <summary>Canal único com o cliente no WhatsApp.</summary>
public class Conversation
{
    /// <summary>Texto livre só é permitido até este tempo depois da última mensagem do cliente (RN-004).</summary>
    private static readonly TimeSpan ServiceWindow = TimeSpan.FromHours(24);

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public required Guid ContactId { get; init; }

    public ConversationControl Control { get; private set; } = ConversationControl.Ai;

    public DateTimeOffset? LastInboundAt { get; private set; }

    public DateTimeOffset? WindowClosesAt => LastInboundAt + ServiceWindow;

    public required DateTimeOffset CreatedAt { get; init; }

    public bool IsWindowOpen(DateTimeOffset now) => now < WindowClosesAt;

    public void GiveControlTo(ConversationControl control) => Control = control;

    /// <summary>Uma mensagem atrasada não encurta a janela.</summary>
    public void RegisterInbound(DateTimeOffset sentAt)
    {
        if (LastInboundAt is null || sentAt > LastInboundAt)
        {
            LastInboundAt = sentAt;
        }
    }
}
