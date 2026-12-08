using AceRental.Application.Exceptions;
using AceRental.Domain.Entities;
using AceRental.Domain.Enum;
using AceRental.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AceRental.Application.Reservations.Command;

/// <summary>Supprime une réservation uniquement si elle est encore dans le panier (statut Basket).</summary>
public record DeleteBasketCommand(Guid ReservationId) : IRequest<bool>;

public class DeleteBasketHandler : IRequestHandler<DeleteBasketCommand, bool>
{
    private readonly IApplicationDbContext _context;
    private readonly IMediator _mediator;

    public DeleteBasketHandler(IApplicationDbContext context, IMediator mediator)
    {
        _context = context;
        _mediator = mediator;
    }

    public async Task<bool> Handle(DeleteBasketCommand request, CancellationToken cancellationToken)
    {
        var status = await _context.Reservations
            .Where(r => r.Id == request.ReservationId)
            .Select(r => (LogisticStatus?)r.LogisticStatus)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(nameof(Reservation), request.ReservationId);

        if (status != LogisticStatus.Basket && status != LogisticStatus.Draft)
            throw new BusinessRuleException($"Seul un panier ou un brouillon peut être supprimé (statut actuel : {status}).");

        return await _mediator.Send(
            new ChangeLogisticStatusCommand { ReservationId = request.ReservationId, Status = LogisticStatus.Deleted },
            cancellationToken);
    }
}
