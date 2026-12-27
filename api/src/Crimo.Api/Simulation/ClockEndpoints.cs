using System.ComponentModel.DataAnnotations;

namespace Crimo.Api.Simulation;

public record ClockChangeRequest([property: Required(ErrorMessage = "Informe o instante.")] DateTimeOffset? Now);

public record ClockResponse(DateTimeOffset Now);

/// <summary>Só para a automação de testes. A rota nem existe fora do desenvolvimento ou sem ligar o ajuste.</summary>
public static class ClockEndpoints
{
    public const string Route = "/simulation/clock";

    public static bool IsClockChangeAllowed(this WebApplicationBuilder builder) =>
        builder.Environment.IsDevelopment() && builder.Configuration.GetValue(SimulatedClock.Setting, false);

    public static void MapClockEndpoints(this WebApplication app)
    {
        if (app.Services.GetRequiredService<TimeProvider>() is SimulatedClock clock)
        {
            var group = app.MapGroup(Route).AllowAnonymous();

            group.MapGet("/", () => new ClockResponse(clock.GetUtcNow()));
            group.MapPut("/", (ClockChangeRequest request) =>
                clock.TryAdvanceTo(request.Now!.Value) ? Results.NoContent() : Results.Conflict());
        }
    }
}
