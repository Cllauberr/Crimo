using Crimo.Infrastructure.Jobs;
using Crimo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Crimo.IntegrationTests.Persistence;

public class JobTableTests : IAsyncDisposable
{
    private readonly string _jobType = $"test-{Guid.NewGuid()}";

    [Fact]
    public async Task Skips_a_job_that_another_transaction_has_locked()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var firstJob = CreateJob(minutesAgo: 2);
        var secondJob = CreateJob(minutesAgo: 1);

        await using (var setup = TestDatabase.CreateContext())
        {
            setup.Jobs.AddRange(firstJob, secondJob);
            await setup.SaveChangesAsync(cancellationToken);
        }

        await using var firstWorker = TestDatabase.CreateContext();
        await using var secondWorker = TestDatabase.CreateContext();
        await using var firstTransaction = await firstWorker.Database.BeginTransactionAsync(cancellationToken);
        await using var secondTransaction = await secondWorker.Database.BeginTransactionAsync(cancellationToken);

        var lockedByFirst = await LockNextJobAsync(firstWorker, cancellationToken);
        var lockedBySecond = await LockNextJobAsync(secondWorker, cancellationToken);

        Assert.Equal(firstJob.Id, lockedByFirst.Id);
        Assert.Equal(secondJob.Id, lockedBySecond.Id);
    }

    public async ValueTask DisposeAsync()
    {
        await using var context = TestDatabase.CreateContext();
        await context.Jobs.Where(job => job.Type == _jobType).ExecuteDeleteAsync();
        GC.SuppressFinalize(this);
    }

    private Task<Job> LockNextJobAsync(CrimoDbContext context, CancellationToken cancellationToken) =>
        context.Jobs
            .FromSql($"SELECT * FROM job WHERE type = {_jobType} ORDER BY run_at LIMIT 1 FOR UPDATE SKIP LOCKED")
            .AsNoTracking()
            .SingleAsync(cancellationToken);

    private Job CreateJob(int minutesAgo) => new()
    {
        Type = _jobType,
        Payload = "{}",
        RunAt = DateTimeOffset.UtcNow.AddMinutes(-minutesAgo),
        CreatedAt = DateTimeOffset.UtcNow,
    };
}
