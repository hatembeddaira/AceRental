using AceRental.Domain.Common;

namespace AceRental.Domain.Entities
{
    public class Pack : BaseEntity
    {
        public string Reference { get; set; }
        public string Name { get; set; }
        public string? Description { get; set; }
        public decimal DailyPriceHT { get; set; }
        public ICollection<PackItem> Items { get; set; } = new List<PackItem>();
        public List<ReservationPacks> Reservations { get; set; } = [];
    }
}