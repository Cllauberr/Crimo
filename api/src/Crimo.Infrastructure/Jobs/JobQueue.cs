using System.Text.Json;
using Crimo.Application.Jobs;
using Crimo.Infrastructure.Persistence;

namespace Crimo.Infrastructure.Jobs;

internal class JobQueue(CrimoDbContext context, TimeProvider clock) : IJobQueue
{
    public void Add(string type, object payload, DateTimeOffset runAt) => context.Jobs.Add(new Job
    {
        Type = type,
        Payload = JsonSerializer.Serialize(payload, JsonSerializerOptions.Web),
        RunAt = runAt,
        CreatedAt = clock.GetUtcNow(),
    });
}
