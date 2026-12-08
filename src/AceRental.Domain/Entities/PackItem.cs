using AceRental.Domain.Common;

namespace AceRental.Domain.Entities
{
    public class PackItem : BaseEntity
    {
        public Guid PackId { get; set; }
        public Pack Pack { get; set; } = null!;
        public Guid EquipmentId { get; set; }
        public Equipment Equipment { get; set; } = null!;
        public int Quantity { get; set; }
    }
}