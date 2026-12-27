using Crimo.Domain.Contacts;
using Crimo.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Contacts;

internal class ContactConfiguration : IEntityTypeConfiguration<Contact>
{
    public const string UniquePhoneIndex = "ux_contact_broker_id_phone_e164";

    public void Configure(EntityTypeBuilder<Contact> builder)
    {
        builder.ToTable("contact");
        builder.Property(contact => contact.Id).ValueGeneratedNever();
        builder.Property(contact => contact.Name).HasMaxLength(Contact.NameMaxLength);
        builder.Property(contact => contact.Phone).HasColumnName("phone_e164").HasMaxLength(16);
        builder.Property(contact => contact.WhatsAppUserId).HasColumnName("whatsapp_user_id");
        builder.Property(contact => contact.Source).HasMaxLength(Contact.SourceMaxLength);
        builder.Property(contact => contact.Stage).HasConversion<string>().HasMaxLength(20);
        builder.Property(contact => contact.LostReason).HasMaxLength(Contact.LostReasonMaxLength);
        builder.Property(contact => contact.Consent).HasConversion<string>().HasMaxLength(20);
        builder.Ignore(contact => contact.IsActive);
        builder.HasQueryFilter(contact => contact.ErasedAt == null);
        builder.HasOne<Broker>().WithMany().HasForeignKey(contact => contact.BrokerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(contact => new { contact.BrokerId, contact.Phone }).IsUnique().HasDatabaseName(UniquePhoneIndex);
        builder.HasIndex(contact => new { contact.BrokerId, contact.WhatsAppUserId }).IsUnique();
    }
}
