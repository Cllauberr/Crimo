using System.Text.Json;
using Crimo.Application.Jobs;

namespace Crimo.Application.Reactivation;

/// <summary>Enviar a mensagem de um cliente do lote.</summary>
/// <param name="ApprovedBody">O texto que o corretor leu ao aprovar. Vazio só em lote iniciado antes de ele ser guardado.</param>
public record ReactivationJob(Guid ItemId, string? ApprovedBody)
{
    public const string Type = "Reactivate";
}

public class ReactivationHandler(ReactivationBatchService service) : IJobHandler
{
    public string Type => ReactivationJob.Type;

    public Task HandleAsync(JsonElement payload, CancellationToken cancellationToken) =>
        service.SendAsync(Read(payload), cancellationToken);

    public Task GiveUpAsync(JsonElement payload, CancellationToken cancellationToken) =>
        service.GiveUpAsync(Read(payload).ItemId, cancellationToken);

    private static ReactivationJob Read(JsonElement payload) =>
        payload.Deserialize<ReactivationJob>(JsonSerializerOptions.Web)!;
}
