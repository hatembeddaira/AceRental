using AceRental.Application.Quotes.Dtos;
using MediatR;

namespace AceRental.Application.Quotes.Command;

public record GenerateQuoteCommand() : IRequest<QuoteDto>
{
    public Guid ReservationId { get; set; }

    /// <summary>PDF du devis (base64, éventuellement en data URI) envoyé par e-mail au client.</summary>
    public string? PdfBase64 { get; set; }
}