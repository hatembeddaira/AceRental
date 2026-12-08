using MediatR;
using Microsoft.EntityFrameworkCore;
using AceRental.Domain.Entities;
using AceRental.Infrastructure.Persistence;
using AceRental.Application.Reservations.Dtos;
using AutoMapper;
using AceRental.Domain.Enum;
using System.Text.Json;
using AceRental.Domain.Extensions;
using AceRental.Application.Payments.Queries;
using AceRental.Application.Exceptions;
using AceRental.Application.Quotes.Command;

namespace AceRental.Application.Reservations.Command
{
    public class ChangeLogisticStatusHandler : IRequestHandler<ChangeLogisticStatusCommand, bool>
    {
        private readonly IApplicationDbContext _context;
        private readonly IMapper _mapper;
        private readonly IMediator _mediator;
        // private readonly IUnitOfWork _unitOfWork;

        public ChangeLogisticStatusHandler(IApplicationDbContext context, IMapper mapper, IMediator mediator)
        {
            _context = context;
            _mapper = mapper;
            _mediator = mediator;
        }

        public async Task<bool> Handle(ChangeLogisticStatusCommand request, CancellationToken cancellationToken)
        {
            var reservation = await _context.Reservations
            .Include(r => r.Quotes)
            .Include(r => r.Payments)
                .FirstOrDefaultAsync(r => r.Id == request.ReservationId, cancellationToken);
            if (reservation == null)
                throw new NotFoundException(nameof(Reservation), request.ReservationId);

            // 1. Validation de la transition
            if (!reservation.LogisticStatus.CanTransitionTo(request.Status, reservation))
                throw new BusinessRuleException($"Transition impossible de {reservation?.LogisticStatus} vers {request.Status} " +
                $"dans le workflow {reservation!.Workflow} avec un statut financière = {reservation!.FinancialStatus}");

            // 2. Snapshot minimal pour l'historique
            var historyEntry = new ReservationHistoryDto
            {
                ReservationId = reservation.Id,
                HistoryType = HistoryType.Logistic,
                VersionNumber = reservation.CurrentVersion,
                ChangeReason = $"Changement de statut",
                DataSnapshotJson = JsonSerializer.Serialize(new { Old = reservation.LogisticStatus.ToString(), New = request.Status.ToString() })
            };
            if (request.Status == LogisticStatus.Deleted)
            {
                // Si le statut devient "Deleted", on ajoute une raison de suppression
                historyEntry.ChangeReason = $"Suppression de la réservation";
                _context.Reservations.Remove(reservation);
            }

            _context.ReservationHistorys.Add(_mapper.Map<ReservationHistory>(historyEntry));
            reservation.CurrentVersion++;
            reservation.LogisticStatus = request.Status;
            await _context.SaveChangesAsync(cancellationToken);            
            // Le changement de statut est enregistré : les actions automatiques en découlent mais ne conditionnent pas le résultat.
            await AutoDeclancheAsync(request.Status, reservation, cancellationToken);
            return true;
        }

        private async Task<bool> AutoDeclancheAsync(LogisticStatus status, Reservation reservation, CancellationToken cancellationToken)
        {
            var result = false;
            switch (status)
            {
                case LogisticStatus.Cancelled:
                    {
                        // Déclenchement automatique du Refunded s'il avait des paiements associés
                        if (reservation.Payments.Any())
                        {
                            await _mediator.Send(new ChangeFinancialStatusCommand() { ReservationId = reservation.Id, Status = FinancialStatus.Refunded }, cancellationToken);
                        }
                        // Annulation du devis associé
                        var quote = reservation.Quotes.FirstOrDefault(x => !x.IsArchived);
                        if (quote != null)
                        {
                            result = await _mediator.Send(new CancelQuoteCommand() { QuoteId = quote.Id }, cancellationToken);
                        }
                    }
                    ;
                    break;

                case LogisticStatus.PickedUp:
                    {
                        // envoi de notification ou email au client pour lui tienr informé que sa commande est expédiée
                    }
                    ;
                    break;

                case LogisticStatus.Returned:
                    {
                        // envoi de notification ou email au SAV pour qu'il puisse faire le suivi de l'état du matériel retourné
                        // et déclencher les actions nécessaires (Checked, Damaged.)
                    }
                    ;
                    break;

                case LogisticStatus.Checked:
                    {
                        // Génération de la facture de location
                        await _mediator.Send(new ChangeFinancialStatusCommand() { ReservationId = reservation.Id, Status = FinancialStatus.RentalInvoiced }, cancellationToken);
                    }
                    ;
                    break;

                case LogisticStatus.Damaged:
                    {
                        // envoi de notification ou email au commercial pour qu'il puisse faire la facture de réparation pour le matériel endommagé
                    }
                    ;
                    break;

                default:
                    break;
            }
            return result;
        }
    }
}