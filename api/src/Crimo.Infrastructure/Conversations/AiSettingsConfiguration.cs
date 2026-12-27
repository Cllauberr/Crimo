using Crimo.Domain.Conversations;
using Crimo.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Conversations;

internal class AiSettingsConfiguration : IEntityTypeConfiguration<AiSettings>
{
    public void Configure(EntityTypeBuilder<AiSettings> builder)
    {
        builder.ToTable("ai_settings");
        builder.HasKey(settings => settings.BrokerId);
        builder.Property(settings => settings.BrokerId).ValueGeneratedNever();
        builder.HasOne<Broker>().WithOne().HasForeignKey<AiSettings>(settings => settings.BrokerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
