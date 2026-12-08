using AceRental.Application.Clients.Dtos;
using AceRental.Application.Invoices.Dtos;
using AceRental.Application.Payments.Dtos;
using AceRental.Application.Quotes.Dtos;
using AceRental.Domain.Enum;

namespace AceRental.Application.Reservations.Dtos
{
    public class ReservationDetailsDto
    {
        public Guid Id { get; set; }
        public required int ReservationNumber { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public required FinancialStatus FinancialStatus { get; set; }
        public required LogisticStatus LogisticStatus { get; set; }
        public required Workflow Workflow { get; set; }
        public decimal TotalHT { get; set; }
        public decimal TVA { get; set; } = 0.20m;
        public decimal TotalTTC => TotalHT * (1 + TVA);    
        public Guid ClientId { get; set; }
        public ClientReservationDto Client { get; set; } = null!;
        public int CurrentVersion { get; set; } = 1;
        public ICollection<ReservationEquipmentsDto> Equipments { get; set; } = [];
        public ICollection<ReservationPacksDto> Packs { get; set; } = [];
        public ICollection<ReservationServicesDto> Services { get; set; } = [];
        public ICollection<InvoiceDto> Invoices { get; set; } = [];
        public ICollection<QuoteDto> Quotes { get; set; } = [];
        public ICollection<PaymentDto> Payments { get; set; } = [];
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        /// <summary>Identifiant (claim sub) de l'utilisateur qui a créé la réservation.</summary>
        public string? CreatedBy { get; set; }
    }
}