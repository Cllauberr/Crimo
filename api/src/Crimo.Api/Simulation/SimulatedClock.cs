namespace Crimo.Api.Simulation;

/// <summary>Relógio que a automação de testes adianta, para ver hoje o que o sistema faz daqui a dois meses.</summary>
public class SimulatedClock : TimeProvider
{
    public const string Setting = "Simulation:AllowClockChange";

    private long _aheadTicks;

    public override DateTimeOffset GetUtcNow() =>
        base.GetUtcNow() + TimeSpan.FromTicks(Interlocked.Read(ref _aheadTicks));

    /// <summary>Falso para um instante que já passou: voltar no tempo deixaria mensagens no futuro.</summary>
    public bool TryAdvanceTo(DateTimeOffset moment)
    {
        var ahead = moment - base.GetUtcNow();

        if (ahead.Ticks < Interlocked.Read(ref _aheadTicks))
        {
            return false;
        }

        Interlocked.Exchange(ref _aheadTicks, ahead.Ticks);
        return true;
    }
}
