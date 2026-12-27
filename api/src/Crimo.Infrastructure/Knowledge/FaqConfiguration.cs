using Crimo.Domain.Knowledge;
using Crimo.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crimo.Infrastructure.Knowledge;

internal class FaqConfiguration : IEntityTypeConfiguration<Faq>
{
    public void Configure(EntityTypeBuilder<Faq> builder)
    {
        builder.ToTable("faq");
        builder.Property(faq => faq.Id).ValueGeneratedNever();
        builder.Property(faq => faq.Question).HasMaxLength(Faq.QuestionMaxLength);
        builder.Property(faq => faq.Answer).HasMaxLength(Faq.AnswerMaxLength);
        builder.HasOne<Broker>().WithMany().HasForeignKey(faq => faq.BrokerId).OnDelete(DeleteBehavior.Restrict);
    }
}
