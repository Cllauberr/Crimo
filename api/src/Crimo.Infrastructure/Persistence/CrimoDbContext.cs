using Crimo.Domain.Audit;
using Crimo.Domain.Contacts;
using Crimo.Infrastructure.Identity;
using Crimo.Infrastructure.Jobs;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Infrastructure.Persistence;

public class CrimoDbContext(DbContextOptions<CrimoDbContext> options) : IdentityUserContext<Broker, Guid>(options)
{
    public DbSet<Contact> Contacts => Set<Contact>();

    public DbSet<StageChange> StageChanges => Set<StageChange>();

    public DbSet<NextAction> NextActions => Set<NextAction>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    public DbSet<Job> Jobs => Set<Job>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(CrimoDbContext).Assembly);
    }
}
