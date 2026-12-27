namespace Crimo.Domain.Contacts;

/// <summary>Um aceite ou uma recusa, com data e origem (RF-013). Serve de prova e nunca muda.</summary>
public class ConsentRecord
{
    public const int OriginMaxLength = 200;

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public required Guid ContactId { get; init; }

    public required ConsentStatus Status { get; init; }

    /// <summary>Como o cliente respondeu, por exemplo "Falou por telefone".</summary>
    public required string Origin { get; init; }

    public required DateTimeOffset RecordedAt { get; init; }
}
