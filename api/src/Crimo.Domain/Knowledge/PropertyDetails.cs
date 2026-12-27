namespace Crimo.Domain.Knowledge;

/// <summary>O que o corretor informa sobre um imóvel.</summary>
public record PropertyDetails(
    string Name, string Type, string Neighborhood, decimal Price, bool IsAvailable, string? Notes);
