using Crimo.Domain.Contacts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Contacts;

internal class ConsentRecordConfiguration : IEntityTypeConfiguration<ConsentRecord>
{
    public void Configure(EntityTypeBuilder<ConsentRecord> builder)
    {
        builder.ToTable("consent_record");
        builder.Property(record => record.Id).ValueGeneratedNever();
        builder.Property(record => record.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(record => record.Origin).HasMaxLength(ConsentRecord.OriginMaxLength);
        builder.HasOne<Contact>().WithMany().HasForeignKey(record => record.ContactId);
    }
}
