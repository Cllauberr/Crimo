using Crimo.Domain.Conversations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Conversations;

internal class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        // Texto e identificador sem limite: recusar um deles faria o WhatsApp reenviar o lote por dias.
        builder.ToTable("message");
        builder.Property(message => message.Id).ValueGeneratedNever();
        builder.Property(message => message.Author).HasConversion<string>().HasMaxLength(20);
        builder.Property(message => message.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(message => message.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasOne<Conversation>().WithMany().HasForeignKey(message => message.ConversationId);
        builder.HasIndex(message => new { message.ConversationId, message.SentAt });
        builder.HasIndex(message => message.ExternalId).IsUnique();
    }
}
