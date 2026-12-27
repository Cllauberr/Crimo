using Crimo.Domain.Conversations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Conversations;

internal class HandoffConfiguration : IEntityTypeConfiguration<Handoff>
{
    public void Configure(EntityTypeBuilder<Handoff> builder)
    {
        builder.ToTable("handoff");
        builder.Property(handoff => handoff.Id).ValueGeneratedNever();
        builder.Property(handoff => handoff.Reason).HasConversion<string>().HasMaxLength(30);
        builder.Property(handoff => handoff.Summary).HasMaxLength(Handoff.SummaryMaxLength);
        builder.HasOne<Conversation>().WithMany().HasForeignKey(handoff => handoff.ConversationId);
        // Só uma aberta por conversa.
        builder.HasIndex(handoff => handoff.ConversationId).IsUnique().HasFilter("resolved_at IS NULL");
    }
}
