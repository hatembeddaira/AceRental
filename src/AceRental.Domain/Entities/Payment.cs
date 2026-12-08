using AceRental.Domain.Enum;
using AceRental.Domain.Common;

namespace AceRental.Domain.Entities
{
    public class Payment : BaseEntity
    {
        public Guid ReservationId { get; set; }
        public decimal Amount { get; set; }
        public DateTime Date { get; set; }
        public PaymentMethod Method { get; set; } // Enum: Cash, Card, Transfer, etc.
        public PaymentType Type { get; set; }     // Enum: Deposit (Acompte), Installment (Tranche), Balance (Solde)
        public string? TransactionId { get; set; }     // Numéro de transaction ou chèque

        public virtual Reservation Reservation { get; set; } = null!;
        public Guid? InvoiceId { get; set; }
        public virtual Invoice? Invoice { get; set; }
    }
}