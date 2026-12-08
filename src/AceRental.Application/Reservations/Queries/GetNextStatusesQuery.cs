using AceRental.Application.Common;
using AceRental.Domain.Common;
using AceRental.Domain.Entities;
using AceRental.Domain.Enum;
using AceRental.Domain.Extensions;
using MediatR;

namespace AceRental.Application.Reservations.Queries;

/// <summary>Statuts atteignables depuis les statuts courants d'une réservation, pour l'utilisateur connecté.</summary>
public record GetNextStatusesQuery(LogisticStatus LogisticStatus, FinancialStatus FinancialStatus, Workflow Workflow)
    : IRequest<NextStatusesDto>;

public class NextStatusesDto
{
    /// <summary>Statuts logistiques que l'API acceptera comme prochaine transition.</summary>
    public List<LogisticStatus> LogisticStatuses { get; set; } = [];

    /// <summary>Type de paiement à enregistrer (Balance ou Deposit), ou null si aucun paiement n'est possible.</summary>
    public PaymentType? PaymentType { get; set; }

    /// <summary>Le contenu (articles, dates) est encore modifiable.</summary>
    public bool Editable { get; set; }
}

public class GetNextStatusesHandler : IRequestHandler<GetNextStatusesQuery, NextStatusesDto>
{
    // Étapes réservées au personnel : saisie commerciale, logistique et contrôle qualité.
    private static readonly LogisticStatus[] StaffOnly =
    [
        LogisticStatus.Draft,
        LogisticStatus.Quote,
        LogisticStatus.PickedUp,
        LogisticStatus.Returned,
        LogisticStatus.Checked,
        LogisticStatus.Damaged,
        LogisticStatus.Finished,
    ];

    // Le panier est propre au client du site : le personnel travaille en brouillon.
    private static readonly LogisticStatus[] ClientOnly = [LogisticStatus.Basket];

    private readonly ICurrentUserService _currentUser;

    public GetNextStatusesHandler(ICurrentUserService currentUser)
    {
        _currentUser = currentUser;
    }

    public Task<NextStatusesDto> Handle(GetNextStatusesQuery request, CancellationToken cancellationToken)
    {
        var reservation = new Reservation
        {
            Workflow = request.Workflow,
            LogisticStatus = request.LogisticStatus,
            FinancialStatus = request.FinancialStatus,
            Client = null!,
        };
        var forbidden = _currentUser.IsClientOnly() ? StaffOnly : ClientOnly;

        var logistic = Enum.GetValues<LogisticStatus>()
            .Where(next => next != request.LogisticStatus
                && !forbidden.Contains(next)
                && request.LogisticStatus.CanTransitionTo(next, reservation))
            .ToList();

        // Un paiement solde la réservation (Paid) ou, à défaut, constitue un acompte (PartiallyPaid).
        PaymentType? payment =
            request.FinancialStatus.CanTransitionTo(FinancialStatus.Paid, reservation) ? Domain.Enum.PaymentType.Balance
            : request.FinancialStatus.CanTransitionTo(FinancialStatus.PartiallyPaid, reservation) ? Domain.Enum.PaymentType.Deposit
            : null;

        return Task.FromResult(new NextStatusesDto
        {
            LogisticStatuses = logistic,
            PaymentType = payment,
            Editable = request.LogisticStatus is LogisticStatus.Draft or LogisticStatus.Basket,
        });
    }
}
