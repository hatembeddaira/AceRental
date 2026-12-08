using System.Net.Mail;
using AceRental.Application.Exceptions;
using AceRental.Domain.Entities;
using AceRental.Infrastructure.Persistence;
using FluentValidation.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AceRental.Application.Newsletter.Command;

public class SubscribeToNewsletterHandler : IRequestHandler<SubscribeToNewsletterCommand>
{
    private const int MaxEmailLength = 254;

    private readonly IApplicationDbContext _context;

    public SubscribeToNewsletterHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    // Le résultat est identique que l'adresse soit déjà inscrite ou non, pour ne pas révéler les abonnés existants.
    public async Task Handle(SubscribeToNewsletterCommand request, CancellationToken cancellationToken)
    {
        var email = (request.Email ?? string.Empty).Trim().ToLowerInvariant();
        if (!IsValidEmail(email))
            throw new ValidationException(new List<ValidationFailure>
            {
                new ValidationFailure(nameof(request.Email), "L'adresse e-mail n'est pas valide.")
            });

        var subscriber = await _context.NewsletterSubscribers
            .FirstOrDefaultAsync(s => s.Email == email, cancellationToken);

        if (subscriber is null)
        {
            _context.NewsletterSubscribers.Add(new NewsletterSubscriber { Email = email });
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Inscription simultanée de la même adresse : la contrainte d'unicité l'a déjà enregistrée.
                if (!await _context.NewsletterSubscribers.AnyAsync(s => s.Email == email, cancellationToken))
                    throw;
            }
            return;
        }

        if (subscriber.IsActive)
            return;

        subscriber.IsActive = true;
        subscriber.SubscribedAt = DateTime.UtcNow;
        subscriber.UnsubscribedAt = null;
        await _context.SaveChangesAsync(cancellationToken);
    }

    private static bool IsValidEmail(string email) =>
        email.Length is > 0 and <= MaxEmailLength
        && MailAddress.TryCreate(email, out var address)
        && address.Address == email
        && address.Host.Contains('.');
}
