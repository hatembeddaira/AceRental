using AceRental.Domain.Common;

namespace AceRental.Domain.Entities
{
    public class NewsletterSubscriber : BaseEntity
    {
        public string Email { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime SubscribedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UnsubscribedAt { get; set; }
        public Guid UnsubscribeToken { get; set; } = Guid.NewGuid();
    }
}