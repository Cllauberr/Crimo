using Crimo.Domain.Conversations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Conversations;

internal class AiRunConfiguration : IEntityTypeConfiguration<AiRun>
{
    public void Configure(EntityTypeBuilder<AiRun> builder)
    {
        builder.ToTable("ai_run");
        builder.Property(run => run.Id).ValueGeneratedNever();
        builder.Property(run => run.Model).HasMaxLength(100);
        builder.Property(run => run.PromptVersion).HasMaxLength(50);
        builder.PrimitiveCollection(run => run.UsedSources);
        builder.Property(run => run.Outcome).HasConversion<string>().HasMaxLength(20);
        builder.HasOne<Conversation>().WithMany().HasForeignKey(run => run.ConversationId);
        builder.HasIndex(run => run.CreatedAt);
    }
}
