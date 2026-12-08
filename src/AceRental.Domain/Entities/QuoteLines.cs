using AceRental.Domain.Common;
using AceRental.Domain.Enum;

namespace AceRental.Domain.Entities
{
    public class QuoteLines : MinBaseEntity
    {
        public Guid QuoteId { get; set; }
        public string Reference { get; set; }
        public string Name { get; set; }
        public decimal DailyPriceHT { get; set; }
        public int Quantity { get; set; }
        public ReservationItemType Type { get; set; }
        public Quote Quote { get; set; } = null!;
    }
}