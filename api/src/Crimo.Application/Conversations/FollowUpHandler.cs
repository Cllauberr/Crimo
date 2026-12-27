using System.Text.Json;
using Crimo.Application.Contacts;
using Crimo.Application.Jobs;

namespace Crimo.Application.Conversations;

public class FollowUpHandler(FollowUpService service) : IJobHandler
{
    public string Type => FollowUpJob.Type;

    public Task HandleAsync(JsonElement payload, CancellationToken cancellationToken) =>
        service.StartAsync(Read(payload), cancellationToken);

    public Task GiveUpAsync(JsonElement payload, CancellationToken cancellationToken) =>
        service.GiveUpAsync(Read(payload), cancellationToken);

    private static Guid Read(JsonElement payload) =>
        payload.Deserialize<FollowUpJob>(JsonSerializerOptions.Web)!.ActionId;
}
