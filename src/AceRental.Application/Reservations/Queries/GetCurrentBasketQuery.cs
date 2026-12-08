using AceRental.Application.Common;
using AceRental.Domain.Common;
using AceRental.Domain.Enum;
using AceRental.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AceRental.Application.Reservations.Queries;

/// <summary>Identifiant du panier (réservation B2C au statut Basket) du client connecté, ou null.</summary>
public record GetCurrentBasketQuery : IRequest<Guid?>;

public class GetCurrentBasketHandler : IRequestHandler<GetCurrentBasketQuery, Guid?>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public GetCurrentBasketHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<Guid?> Handle(GetCurrentBasketQuery request, CancellationToken cancellationToken)
    {
        var email = _currentUser.Email?.Trim().ToLower();
        if (string.IsNullOrEmpty(email))
            return null;

        // Le panier d'un membre du personnel naît en brouillon : on retient ses propres brouillons
        // établis à son nom (et non ceux saisis pour d'autres clients).
        var userId = _currentUser.UserId;
        var isClient = _currentUser.IsClientOnly();

        return await _context.Reservations
            .Where(r => r.Client.Email.ToLower() == email
                && ((r.Workflow == Workflow.B2C && r.LogisticStatus == LogisticStatus.Basket)
                    || (!isClient && r.LogisticStatus == LogisticStatus.Draft && r.CreatedBy == userId)))
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => (Guid?)r.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
