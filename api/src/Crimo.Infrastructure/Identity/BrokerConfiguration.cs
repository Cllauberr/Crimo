using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Identity;

internal class BrokerConfiguration :
    IEntityTypeConfiguration<Broker>,
    IEntityTypeConfiguration<IdentityUserClaim<Guid>>,
    IEntityTypeConfiguration<IdentityUserLogin<Guid>>,
    IEntityTypeConfiguration<IdentityUserToken<Guid>>
{
    public void Configure(EntityTypeBuilder<Broker> builder)
    {
        builder.ToTable("broker");
        builder.Property(broker => broker.Id).ValueGeneratedNever();
        builder.Property(broker => broker.Name).HasMaxLength(200);
        builder.Property(broker => broker.WhatsAppPhoneNumberId).HasColumnName("whatsapp_phone_number_id").HasMaxLength(100);
        builder.HasIndex(broker => broker.WhatsAppPhoneNumberId).IsUnique();
    }

    public void Configure(EntityTypeBuilder<IdentityUserClaim<Guid>> builder) => builder.ToTable("broker_claim");

    public void Configure(EntityTypeBuilder<IdentityUserLogin<Guid>> builder) => builder.ToTable("broker_login");

    public void Configure(EntityTypeBuilder<IdentityUserToken<Guid>> builder) => builder.ToTable("broker_token");
}
