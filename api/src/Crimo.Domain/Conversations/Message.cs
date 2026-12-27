namespace Crimo.Domain.Conversations;

/// <summary>Mensagem recebida ou enviada, guardada sem alteração (RN-013).</summary>
public class Message
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public required Guid ConversationId { get; init; }

    public required MessageAuthor Author { get; init; }

    public required MessageType Type { get; init; }

    /// <summary>Texto ou legenda. Vazio em áudio e em mídia sem legenda.</summary>
    public string? Body { get; init; }

    /// <summary>Identificador do WhatsApp. É único, e por isso um evento repetido não duplica a mensagem.</summary>
    public string? ExternalId { get; init; }

    /// <summary>Nas enviadas, avança conforme <see cref="DeliveryProgress"/>.</summary>
    public required MessageStatus Status { get; init; }

    public required DateTimeOffset SentAt { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}
