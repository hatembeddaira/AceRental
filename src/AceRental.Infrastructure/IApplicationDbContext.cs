using AceRental.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AceRental.Infrastructure.Persistence;

public interface IApplicationDbContext
{
    DbSet<Equipment> Equipments { get; }
    DbSet<Pack> Packs { get; }
    DbSet<PackItem> PackItems { get; }
    DbSet<Client> Clients { get; }
    DbSet<Reservation> Reservations { get; }
    DbSet<ReservationHistory> ReservationHistorys { get; }
    DbSet<ReservationEquipments> ReservationEquipments { get; }
    DbSet<ReservationPacks> ReservationPacks { get; }
    DbSet<ReservationServices> ReservationServices { get; }
    DbSet<Quote> Quotes { get; }
    DbSet<QuoteLines> QuoteLines { get; }
    DbSet<Invoice> Invoices { get; }
    DbSet<InvoiceLines> InvoiceLines { get; }
    DbSet<Payment> Payments { get; }
    DbSet<Service> Services { get; }
    DbSet<NewsletterSubscriber> NewsletterSubscribers { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
