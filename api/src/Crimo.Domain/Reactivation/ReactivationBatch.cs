namespace Crimo.Domain.Reactivation;

/// <summary>Grupo de clientes antigos que o corretor mandou retomar (RF-012).</summary>
public class ReactivationBatch
{
    /// <summary>Lotes pequenos protegem o número do corretor no WhatsApp. Hipótese, até a Q-23.</summary>
    public const int MaxSize = 20;

    /// <summary>Quantos pedidos para parar interrompem o lote. Hipótese, até a Q-23.</summary>
    public const int MaxRefusals = 2;

    /// <summary>As mensagens saem aos poucos, para dar tempo de o lote parar. Hipótese.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public required Guid BrokerId { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset? InterruptedAt { get; private set; }

    public void Interrupt(DateTimeOffset now) => InterruptedAt ??= now;
}
