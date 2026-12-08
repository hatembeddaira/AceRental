using AceRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AceRental.Infrastructure.Configurations
{
    public class NewsletterSubscriberConfiguration : IEntityTypeConfiguration<NewsletterSubscriber>
    {
        public void Configure(EntityTypeBuilder<NewsletterSubscriber> builder)
        {
            if (builder is null)
            {
                return;
            }

            builder.ToTable("NewsletterSubscribers");
            builder.Property(s => s.Email)
                .HasMaxLength(254)
                .IsRequired();
            builder.HasIndex(s => s.Email)
                .IsUnique();
            builder.HasIndex(s => s.UnsubscribeToken)
                .IsUnique();
        }
    }
}
