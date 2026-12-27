using Crimo.Domain.Spending;
using Crimo.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Spending;

internal class DailySpendConfiguration : IEntityTypeConfiguration<DailySpend>
{
    public void Configure(EntityTypeBuilder<DailySpend> builder)
    {
        builder.ToTable("daily_spend");
        builder.HasKey(spend => new { spend.BrokerId, spend.Day });
        // Uma consulta à IA custa frações de centavo.
        builder.Property(spend => spend.Amount).HasPrecision(12, 6);
        builder.HasOne<Broker>().WithMany().HasForeignKey(spend => spend.BrokerId).OnDelete(DeleteBehavior.Restrict);
    }
}
