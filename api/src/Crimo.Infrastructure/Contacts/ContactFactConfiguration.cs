using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Contacts;

internal class ContactFactConfiguration : IEntityTypeConfiguration<ContactFact>
{
    public void Configure(EntityTypeBuilder<ContactFact> builder)
    {
        builder.ToTable("contact_fact");
        builder.Property(fact => fact.Id).ValueGeneratedNever();
        builder.Property(fact => fact.Kind).HasConversion<string>().HasMaxLength(30);
        builder.Property(fact => fact.Value).HasMaxLength(ContactFact.ValueMaxLength);
        builder.Property(fact => fact.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasOne<Contact>().WithMany().HasForeignKey(fact => fact.ContactId);
        builder.HasOne<Message>().WithMany().HasForeignKey(fact => fact.SourceMessageId);
        builder.HasIndex(fact => new { fact.ContactId, fact.Kind });
    }
}
