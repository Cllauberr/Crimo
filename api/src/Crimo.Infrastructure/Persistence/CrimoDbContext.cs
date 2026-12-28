using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Domain.Knowledge;
using Crimo.Domain.Notifications;
using Crimo.Domain.Reactivation;
using Crimo.Domain.Spending;
using Crimo.Infrastructure.Identity;
using Crimo.Infrastructure.Jobs;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Infrastructure.Persistence;

public class CrimoDbContext(DbContextOptions<CrimoDbContext> options) : IdentityUserContext<Broker, Guid>(options)
{
    public DbSet<Contact> Contacts => Set<Contact>();

    public DbSet<StageChange> StageChanges => Set<StageChange>();

    public DbSet<ConsentRecord> ConsentRecords => Set<ConsentRecord>();

    public DbSet<ContactFact> ContactFacts => Set<ContactFact>();

    public DbSet<NextAction> NextActions => Set<NextAction>();

    public DbSet<Conversation> Conversations => Set<Conversation>();

    public DbSet<Message> Messages => Set<Message>();

    public DbSet<Handoff> Handoffs => Set<Handoff>();

    public DbSet<AiRun> AiRuns => Set<AiRun>();

    public DbSet<AiSettings> AiSettings => Set<AiSettings>();

    public DbSet<Property> Properties => Set<Property>();

    public DbSet<PropertyPriceChange> PropertyPriceChanges => Set<PropertyPriceChange>();

    public DbSet<Faq> Faqs => Set<Faq>();

    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();

    public DbSet<ReactivationBatch> ReactivationBatches => Set<ReactivationBatch>();

    public DbSet<ReactivationItem> ReactivationItems => Set<ReactivationItem>();

    public DbSet<DailySpend> DailySpends => Set<DailySpend>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    public DbSet<Job> Jobs => Set<Job>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(CrimoDbContext).Assembly);
    }
}
