namespace Crimo.Infrastructure.Jobs;

public class Job
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required string Type { get; init; }

    public required string Payload { get; init; }

    public required DateTimeOffset RunAt { get; set; }

    public int Attempts { get; set; }

    public JobStatus Status { get; set; } = JobStatus.Pending;

    public string? LastError { get; set; }

    public required DateTimeOffset CreatedAt { get; init; }
}
