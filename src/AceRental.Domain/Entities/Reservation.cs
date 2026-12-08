using System.ComponentModel;
using AceRental.Domain.Common;
using AceRental.Domain.Enum;

namespace AceRental.Domain.Entities
{
    public class Reservation : BaseEntity
    {
        public int ReservationNumber { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public FinancialStatus FinancialStatus { get; set; }
        public LogisticStatus LogisticStatus { get; set; }
        public Workflow Workflow { get; set; }
        public decimal TotalHT { get; set; }
        public decimal TVA { get; set; }
        public decimal TotalTTC { get; set; }
        public Guid ClientId { get; set; }
        public Client Client { get; set; }
        public int CurrentVersion { get; set; } = 1;
        public List<ReservationEquipments> Equipments { get; set; } = [];
        public List<ReservationPacks> Packs { get; set; } = [];
        public List<ReservationServices> Services { get; set; } = [];
        public List<ReservationHistory> History { get; set; } = [];
        public List<Invoice> Invoices { get; set; } = [];
        public List<Quote> Quotes { get; set; } = [];
        public List<Payment> Payments { get; set; } = [];
    }
}