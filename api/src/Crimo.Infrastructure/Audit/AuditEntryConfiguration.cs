using Crimo.Domain.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Audit;

internal class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("audit_entry");
        builder.Property(entry => entry.Id).ValueGeneratedNever();
        builder.Property(entry => entry.Actor).HasConversion<string>().HasMaxLength(20);
        builder.Property(entry => entry.Action).HasConversion<string>().HasMaxLength(50);
        builder.Property(entry => entry.Entity).HasMaxLength(50);
        builder.HasIndex(entry => entry.OccurredAt);
    }
}
