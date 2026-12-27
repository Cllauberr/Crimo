namespace Crimo.Domain.Contacts;

/// <summary>Um dado de qualificação do cliente e a mensagem de onde ele saiu (RF-004).</summary>
public class ContactFact
{
    public const int ValueMaxLength = 500;

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public required Guid ContactId { get; init; }

    public required FactKind Kind { get; init; }

    public required string Value { get; init; }

    /// <summary>Vazio quando o corretor escreveu o valor.</summary>
    public Guid? SourceMessageId { get; init; }

    public required FactStatus Status { get; set; }

    public required DateTimeOffset CreatedAt { get; init; }
}
