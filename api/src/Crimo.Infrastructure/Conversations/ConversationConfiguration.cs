using Crimo.Domain.Contacts;
using Crimo.Domain.Conversations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Conversations;

internal class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable("conversation");
        builder.Property(conversation => conversation.Id).ValueGeneratedNever();
        builder.Property(conversation => conversation.Control).HasConversion<string>().HasMaxLength(20);
        builder.Ignore(conversation => conversation.WindowClosesAt);
        builder.HasOne<Contact>().WithOne().HasForeignKey<Conversation>(conversation => conversation.ContactId);
    }
}
