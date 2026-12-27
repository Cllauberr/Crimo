using Crimo.Domain.Conversations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Conversations;

internal class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        // Texto sem limite: recusar uma mensagem faria o WhatsApp reenviar o lote por dias.
        builder.ToTable("message");
        builder.Property(message => message.Id).ValueGeneratedNever();
        builder.Property(message => message.Author).HasConversion<string>().HasMaxLength(20);
        builder.Property(message => message.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(message => message.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(message => message.TemplateName).HasMaxLength(100);
        builder.HasOne<Conversation>().WithMany().HasForeignKey(message => message.ConversationId);
        builder.HasOne<AiRun>().WithMany().HasForeignKey(message => message.AiRunId);
        builder.Ignore(message => message.IsPendingReply);
        builder.HasIndex(message => new { message.ConversationId, message.SentAt });
        builder.HasIndex(message => message.ExternalId).IsUnique();
    }
}
