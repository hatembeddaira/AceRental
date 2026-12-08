using AceRental.Application.Exceptions;
using AceRental.Domain.Common;
using AceRental.Domain.Entities;
using AceRental.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AceRental.Application.Clients.Command;

/// <summary>
/// Garantit qu'un client existe pour l'utilisateur connecté (recherche par e-mail, création sinon).
/// Appelé après l'inscription et à chaque connexion ; renvoie l'identifiant du client.
/// </summary>
public record EnsureCurrentClientCommand : IRequest<Guid>;

public class EnsureCurrentClientHandler : IRequestHandler<EnsureCurrentClientCommand, Guid>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public EnsureCurrentClientHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<Guid> Handle(EnsureCurrentClientCommand request, CancellationToken cancellationToken)
    {
        var email = _currentUser.Email?.Trim();
        if (string.IsNullOrEmpty(email))
            throw new NotFoundException("L'adresse e-mail de l'utilisateur connecté est introuvable.");

        var normalizedEmail = email.ToLower();
        var existingId = await _context.Clients
            .Where(c => c.Email.ToLower() == normalizedEmail)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (existingId != null)
            return existingId.Value;

        var (firstName, lastName) = SplitName(_currentUser.UserName, email);
        var client = new Client { FirstName = firstName, LastName = lastName, Email = email };
        _context.Clients.Add(client);
        await _context.SaveChangesAsync(cancellationToken);
        return client.Id;
    }

    // "Jean Dupont" → ("Jean", "Dupont") ; sans nom complet, la partie locale de l'e-mail sert de prénom.
    private static (string FirstName, string LastName) SplitName(string? fullName, string email)
    {
        var name = fullName?.Trim();
        if (string.IsNullOrEmpty(name) || name.Contains('@'))
            return (email.Split('@')[0], string.Empty);

        var parts = name.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return (parts[0], parts.Length > 1 ? parts[1] : string.Empty);
    }
}
