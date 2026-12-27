namespace Crimo.Domain.Knowledge;

/// <summary>Imóvel que a IA pode citar. Ela só informa o que está aqui (RN-001).</summary>
public class Property
{
    public const int NameMaxLength = 200;
    public const int TypeMaxLength = 100;
    public const int NeighborhoodMaxLength = 100;
    public const int NotesMaxLength = 1000;
    public const decimal MaxPrice = 9_999_999_999.99m;

    private Property()
    {
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid BrokerId { get; private init; }

    public string Name { get; private set; } = string.Empty;

    public string Type { get; private set; } = string.Empty;

    public string Neighborhood { get; private set; } = string.Empty;

    public decimal Price { get; private set; }

    public bool IsAvailable { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset CreatedAt { get; private init; }

    public static Property Create(Guid brokerId, PropertyDetails details, DateTimeOffset now)
    {
        var property = new Property { BrokerId = brokerId, CreatedAt = now };
        property.Update(details);
        return property;
    }

    /// <summary>Devolve falso quando nada mudou.</summary>
    public bool Update(PropertyDetails details)
    {
        if (!IsValidPrice(details.Price))
        {
            throw new ArgumentException("Preço fora do permitido.", nameof(details));
        }

        var before = (Name, Type, Neighborhood, Price, IsAvailable, Notes);

        Name = details.Name.Trim();
        Type = details.Type.Trim();
        Neighborhood = details.Neighborhood.Trim();
        Price = details.Price;
        IsAvailable = details.IsAvailable;
        Notes = string.IsNullOrWhiteSpace(details.Notes) ? null : details.Notes.Trim();

        return before != (Name, Type, Neighborhood, Price, IsAvailable, Notes);
    }

    /// <summary>Mais de duas casas seriam arredondadas pelo banco, e a IA informaria outro valor.</summary>
    public static bool IsValidPrice(decimal price) =>
        price is > 0 and <= MaxPrice && decimal.Round(price, 2) == price;
}
