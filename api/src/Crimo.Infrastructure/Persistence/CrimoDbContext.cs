using Crimo.Infrastructure.Jobs;
using Microsoft.EntityFrameworkCore;

namespace Crimo.Infrastructure.Persistence;

public class CrimoDbContext(DbContextOptions<CrimoDbContext> options) : DbContext(options)
{
    public DbSet<Job> Jobs => Set<Job>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CrimoDbContext).Assembly);
}
