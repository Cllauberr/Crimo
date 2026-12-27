using Crimo.Domain.Reactivation;
using Crimo.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Reactivation;

internal class ReactivationBatchConfiguration : IEntityTypeConfiguration<ReactivationBatch>
{
    public void Configure(EntityTypeBuilder<ReactivationBatch> builder)
    {
        builder.ToTable("reactivation_batch");
        builder.Property(batch => batch.Id).ValueGeneratedNever();
        builder.HasOne<Broker>().WithMany().HasForeignKey(batch => batch.BrokerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(batch => new { batch.BrokerId, batch.CreatedAt });
    }
}
