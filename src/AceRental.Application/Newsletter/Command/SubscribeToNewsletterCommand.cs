using MediatR;

namespace AceRental.Application.Newsletter.Command;

public record SubscribeToNewsletterCommand(string Email) : IRequest;
