using System.Text.Json;
using Crimo.Application.Jobs;

namespace Crimo.Application.Conversations;

public class SendMessageHandler(BrokerConversationService service) : IJobHandler
{
    public string Type => SendMessageJob.Type;

    public Task HandleAsync(JsonElement payload, CancellationToken cancellationToken) =>
        service.DeliverAsync(Read(payload), cancellationToken);

    public Task GiveUpAsync(JsonElement payload, CancellationToken cancellationToken) =>
        service.GiveUpAsync(Read(payload), cancellationToken);

    private static SendMessageJob Read(JsonElement payload) =>
        payload.Deserialize<SendMessageJob>(JsonSerializerOptions.Web)!;
}
