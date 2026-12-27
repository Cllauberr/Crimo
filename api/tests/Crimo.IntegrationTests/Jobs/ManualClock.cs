namespace Crimo.IntegrationTests.Jobs;

/// <summary>Relógio que só anda quando o teste manda.</summary>
internal sealed class ManualClock : TimeProvider
{
    // O banco guarda microssegundos; um valor redondo volta igual.
    private DateTimeOffset _now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan time) => _now += time;
}
