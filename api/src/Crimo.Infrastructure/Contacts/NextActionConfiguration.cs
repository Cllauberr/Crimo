using Crimo.Domain.Contacts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Contacts;

internal class NextActionConfiguration : IEntityTypeConfiguration<NextAction>
{
    public void Configure(EntityTypeBuilder<NextAction> builder)
    {
        builder.ToTable("next_action");
        builder.Property(action => action.Id).ValueGeneratedNever();
        builder.Property(action => action.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(action => action.Note).HasMaxLength(NextAction.NoteMaxLength);
        builder.Property(action => action.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(action => action.CreatedBy).HasConversion<string>().HasMaxLength(20);
        builder.HasOne<Contact>().WithMany().HasForeignKey(action => action.ContactId);
        builder.HasIndex(action => new { action.Status, action.DueAt });
    }
}
