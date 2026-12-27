using Crimo.Domain.Contacts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Contacts;

internal class StageChangeConfiguration : IEntityTypeConfiguration<StageChange>
{
    public void Configure(EntityTypeBuilder<StageChange> builder)
    {
        builder.ToTable("stage_change");
        builder.Property(change => change.Id).ValueGeneratedNever();
        builder.Property(change => change.FromStage).HasConversion<string>().HasMaxLength(20);
        builder.Property(change => change.ToStage).HasConversion<string>().HasMaxLength(20);
        builder.Property(change => change.ChangedBy).HasConversion<string>().HasMaxLength(20);
        builder.HasOne<Contact>().WithMany().HasForeignKey(change => change.ContactId);
    }
}
