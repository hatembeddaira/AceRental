using AceRental.Application.Exceptions;
using AceRental.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AceRental.Application.Newsletter.Command;

public class UnsubscribeFromNewsletterHandler : IRequestHandler<UnsubscribeFromNewsletterCommand>
{
    private readonly IApplicationDbContext _context;

    public UnsubscribeFromNewsletterHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(UnsubscribeFromNewsletterCommand request, CancellationToken cancellationToken)
    {
        var subscriber = await _context.NewsletterSubscribers
            .FirstOrDefaultAsync(s => s.UnsubscribeToken == request.Token, cancellationToken)
            ?? throw new NotFoundException("Le lien de désinscription n'est pas valide.");

        if (!subscriber.IsActive)
            return;

        subscriber.IsActive = false;
        subscriber.UnsubscribedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
    }
}
