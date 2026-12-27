using Crimo.Infrastructure.Identity;
using Crimo.Infrastructure.Jobs;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Infrastructure.Persistence;

public class CrimoDbContext(DbContextOptions<CrimoDbContext> options) : IdentityUserContext<Broker, Guid>(options)
{
    public DbSet<Job> Jobs => Set<Job>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(CrimoDbContext).Assembly);
    }
}
