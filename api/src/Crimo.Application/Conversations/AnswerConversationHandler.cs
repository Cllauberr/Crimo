using System.Text.Json;
using Crimo.Application.Jobs;

namespace Crimo.Application.Conversations;

public class AnswerConversationHandler(AnswerService answers) : IJobHandler
{
    public string Type => AnswerConversationJob.Type;

    public Task HandleAsync(JsonElement payload, CancellationToken cancellationToken) =>
        answers.AnswerAsync(Read(payload), cancellationToken);

    public Task GiveUpAsync(JsonElement payload, CancellationToken cancellationToken) =>
        answers.GiveUpAsync(Read(payload), cancellationToken);

    private static AnswerConversationJob Read(JsonElement payload) =>
        payload.Deserialize<AnswerConversationJob>(JsonSerializerOptions.Web)!;
}
