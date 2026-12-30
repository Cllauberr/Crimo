using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Crimo.IntegrationTests.Persistence;

public class AuditEntryTableTests
{
    [Fact]
    public async Task Stores_each_action_by_name()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var brokerId = Guid.NewGuid();
        await using var context = TestDatabase.CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        context.AuditEntries.AddRange(Enum.GetValues<AuditAction>().Select(action => new AuditEntry
        {
            BrokerId = brokerId,
            Actor = AuditActor.Broker,
            Action = action,
            Entity = nameof(Contact),
            EntityId = Guid.NewGuid(),
            OccurredAt = DateTimeOffset.UtcNow,
        }));
        await context.SaveChangesAsync(cancellationToken);

        var stored = await context.Database
            .SqlQuery<string>($"SELECT action AS \"Value\" FROM audit_entry WHERE broker_id = {brokerId}")
            .ToListAsync(cancellationToken);

        Assert.Equal(
            [
                "BatchStarted", "Confirmed", "ConsentRegistered", "Created", "Erased", "Imported", "LoggedIn",
                "LoggedOut", "LoginBlocked", "LoginRefused", "PasswordChanged", "ReturnedToAi", "StageChanged",
                "TakenOver", "TurnedOff", "TurnedOn", "Updated",
            ],
            stored.Order(StringComparer.Ordinal));
    }
}
