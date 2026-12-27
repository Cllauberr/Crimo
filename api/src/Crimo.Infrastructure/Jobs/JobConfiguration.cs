using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Jobs;

internal class JobConfiguration : IEntityTypeConfiguration<Job>
{
    public void Configure(EntityTypeBuilder<Job> builder)
    {
        builder.ToTable("job");
        builder.Property(job => job.Id).ValueGeneratedNever();
        builder.Property(job => job.Type).HasMaxLength(100);
        builder.Property(job => job.Payload).HasColumnType("jsonb");
        builder.Property(job => job.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(job => new { job.Status, job.RunAt });
    }
}
