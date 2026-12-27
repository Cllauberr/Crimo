using System.Text.Json;
using Crimo.Application.Jobs;

namespace Crimo.Application.Reactivation;

/// <summary>Enviar a mensagem de um cliente do lote.</summary>
public record ReactivationJob(Guid ItemId)
{
    public const string Type = "Reactivate";
}

public class ReactivationHandler(ReactivationBatchService service) : IJobHandler
{
    public string Type => ReactivationJob.Type;

    public Task HandleAsync(JsonElement payload, CancellationToken cancellationToken) =>
        service.SendAsync(Read(payload), cancellationToken);

    public Task GiveUpAsync(JsonElement payload, CancellationToken cancellationToken) =>
        service.GiveUpAsync(Read(payload), cancellationToken);

    private static Guid Read(JsonElement payload) =>
        payload.Deserialize<ReactivationJob>(JsonSerializerOptions.Web)!.ItemId;
}
