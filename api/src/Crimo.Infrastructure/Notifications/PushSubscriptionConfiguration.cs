using Crimo.Domain.Notifications;
using Crimo.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Notifications;

internal class PushSubscriptionConfiguration : IEntityTypeConfiguration<PushSubscription>
{
    public void Configure(EntityTypeBuilder<PushSubscription> builder)
    {
        builder.ToTable("push_subscription");
        builder.Property(subscription => subscription.Id).ValueGeneratedNever();
        builder.Property(subscription => subscription.Endpoint).HasMaxLength(PushSubscription.EndpointMaxLength);
        builder.Property(subscription => subscription.P256dh).HasColumnName("p256dh").HasMaxLength(100);
        builder.Property(subscription => subscription.Auth).HasMaxLength(50);
        builder.HasIndex(subscription => subscription.Endpoint).IsUnique();
        builder.HasOne<Broker>().WithMany().HasForeignKey(subscription => subscription.BrokerId).OnDelete(DeleteBehavior.Restrict);
    }
}
