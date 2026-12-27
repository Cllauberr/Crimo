namespace Crimo.Domain.Conversations;

/// <summary>Ajustes da IA do corretor. Sem registro, ela está ligada.</summary>
public class AiSettings
{
    public required Guid BrokerId { get; init; }

    public bool IsEnabled { get; set; } = true;
}
