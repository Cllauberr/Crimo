namespace Crimo.Domain.Knowledge;

/// <summary>Preço anterior de um imóvel, guardado a cada mudança (UC-007).</summary>
public class PropertyPriceChange
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public required Guid PropertyId { get; init; }

    public required decimal OldPrice { get; init; }

    public required decimal NewPrice { get; init; }

    public required DateTimeOffset ChangedAt { get; init; }
}
