using Crimo.Domain.Knowledge;
using Crimo.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Knowledge;

internal class PropertyConfiguration : IEntityTypeConfiguration<Property>
{
    public void Configure(EntityTypeBuilder<Property> builder)
    {
        builder.ToTable("property", table => table.HasCheckConstraint("ck_property_price", "price > 0"));
        builder.Property(property => property.Id).ValueGeneratedNever();
        builder.Property(property => property.Name).HasMaxLength(Property.NameMaxLength);
        builder.Property(property => property.Type).HasMaxLength(Property.TypeMaxLength);
        builder.Property(property => property.Neighborhood).HasMaxLength(Property.NeighborhoodMaxLength);
        builder.Property(property => property.Price).HasPrecision(12, 2);
        builder.Property(property => property.Notes).HasMaxLength(Property.NotesMaxLength);
        builder.HasOne<Broker>().WithMany().HasForeignKey(property => property.BrokerId).OnDelete(DeleteBehavior.Restrict);
    }
}
