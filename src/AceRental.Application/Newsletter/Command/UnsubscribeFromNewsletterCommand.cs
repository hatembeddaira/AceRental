using MediatR;

namespace AceRental.Application.Newsletter.Command;

public record UnsubscribeFromNewsletterCommand(Guid Token) : IRequest;
