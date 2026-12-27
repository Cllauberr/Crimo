using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Crimo.Domain.Reactivation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Reactivation;

internal class ReactivationItemConfiguration : IEntityTypeConfiguration<ReactivationItem>
{
    public void Configure(EntityTypeBuilder<ReactivationItem> builder)
    {
        builder.ToTable("reactivation_item");
        builder.Property(item => item.Id).ValueGeneratedNever();
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(item => item.Reason).HasMaxLength(ReactivationItem.ReasonMaxLength);
        builder.HasOne<ReactivationBatch>().WithMany().HasForeignKey(item => item.BatchId);
        builder.HasOne<Contact>().WithMany().HasForeignKey(item => item.ContactId);
        builder.HasOne<Message>().WithMany().HasForeignKey(item => item.MessageId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(item => new { item.BatchId, item.ContactId }).IsUnique();
    }
}
