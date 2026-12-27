using System.Text.Json;
using Crimo.Application.Jobs;

namespace Crimo.Application.Conversations;

public class SendTemplateHandler(TemplateService service) : IJobHandler
{
    public string Type => SendTemplateJob.Type;

    public Task HandleAsync(JsonElement payload, CancellationToken cancellationToken) =>
        service.DeliverAsync(Read(payload), cancellationToken);

    public Task GiveUpAsync(JsonElement payload, CancellationToken cancellationToken) =>
        service.GiveUpAsync(Read(payload), "O WhatsApp não aceitou.", cancellationToken);

    private static SendTemplateJob Read(JsonElement payload) =>
        payload.Deserialize<SendTemplateJob>(JsonSerializerOptions.Web)!;
}
