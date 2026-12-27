using Crimo.Domain.Knowledge;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Knowledge;

internal class PropertyPriceChangeConfiguration : IEntityTypeConfiguration<PropertyPriceChange>
{
    public void Configure(EntityTypeBuilder<PropertyPriceChange> builder)
    {
        builder.ToTable("property_price_history");
        builder.Property(change => change.Id).ValueGeneratedNever();
        builder.Property(change => change.OldPrice).HasPrecision(12, 2);
        builder.Property(change => change.NewPrice).HasPrecision(12, 2);
        builder.HasOne<Property>().WithMany().HasForeignKey(change => change.PropertyId);
    }
}
