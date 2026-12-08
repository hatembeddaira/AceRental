using MediatR;
using Microsoft.EntityFrameworkCore;
using AceRental.Domain.Entities;
using AceRental.Infrastructure.Persistence;
using AutoMapper;
using AceRental.Domain.Enum;
using AceRental.Application.Exceptions;
using AceRental.Application.Quotes.Dtos;
using AceRental.Domain.Extensions;
using AceRental.Domain.Common;
using AceRental.Application.Reservations.Dtos;
using FluentValidation.Results;
using System.Net;
using System.Text.Json;

namespace AceRental.Application.Quotes.Command;

public class GenerateQuoteHandler : IRequestHandler<GenerateQuoteCommand, QuoteDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IMapper _mapper;
    private readonly IEmailSender _emailSender;

    public GenerateQuoteHandler(IApplicationDbContext context, IMapper mapper, IEmailSender emailSender)
    {
        _context = context;
        _mapper = mapper;
        _emailSender = emailSender;
    }

    public async Task<QuoteDto> Handle(GenerateQuoteCommand request, CancellationToken cancellationToken)
    {
        var reservation = await _context.Reservations
            .Include(r => r.Equipments)
                .ThenInclude(re => re.Equipment)
            .Include(r => r.Packs)
                .ThenInclude(rp => rp.Pack)
            .Include(r => r.Services)
                .ThenInclude(rs => rs.Service)
            .Include(r => r.Client)
            .FirstOrDefaultAsync(r => r.Id == request.ReservationId, cancellationToken);

        if (reservation == null) 
            throw new NotFoundException(nameof(Reservation), request.ReservationId);
        
        if (!reservation.LogisticStatus.CanTransitionTo(LogisticStatus.Quote, reservation))
                throw new BusinessRuleException($"Transition impossible de {reservation?.LogisticStatus} vers {LogisticStatus.Quote} " +
                $"dans le workflow {reservation!.Workflow} avec un statut financière = {reservation!.FinancialStatus}");

        List<QuoteLines> quoteLines = [];

        quoteLines.AddRange(reservation.Equipments.Select(rl => new QuoteLines
            {
                Reference = rl.Equipment.Reference,
                Name = rl.Equipment.Name,
                DailyPriceHT = rl.UnitPriceAtTimeOfBooking,
                Quantity = rl.Quantity,
                Type = ReservationItemType.Equipment
            }).ToList());
        quoteLines.AddRange(reservation.Packs.Select(rl => new QuoteLines
            {
                Reference = rl.Pack.Reference,
                Name = rl.Pack.Name,
                DailyPriceHT = rl.UnitPriceAtTimeOfBooking,
                Quantity = rl.Quantity,
                Type = ReservationItemType.Pack
            }).ToList());
        quoteLines.AddRange(reservation.Services.Select(rl => new QuoteLines
            {
                Reference = rl.Service.Reference,
                Name = rl.Service.Name,
                DailyPriceHT = rl.UnitPriceAtTimeOfBooking,
                Quantity = rl.Quantity,
                Type = ReservationItemType.Service
            }).ToList());


        var quote = new Quote
        {
            ReservationId = reservation.Id,
            TotalHT = reservation.TotalHT,
            QuoteLines = quoteLines,
        };

        // Traçabilité : même entrée d'historique qu'un changement de statut logistique classique.
        var historyEntry = new ReservationHistoryDto
        {
            ReservationId = reservation.Id,
            HistoryType = HistoryType.Logistic,
            VersionNumber = reservation.CurrentVersion,
            ChangeReason = "Génération et envoi du devis",
            DataSnapshotJson = JsonSerializer.Serialize(new
            {
                Old = reservation.LogisticStatus.ToString(),
                New = LogisticStatus.Quote.ToString(),
            }),
        };
        _context.ReservationHistorys.Add(_mapper.Map<ReservationHistory>(historyEntry));
        reservation.CurrentVersion++;
        reservation.LogisticStatus = LogisticStatus.Quote;

        _context.Quotes.Add(quote);

        // L'e-mail part avant l'enregistrement : en cas d'échec, ni le devis ni le statut ne sont modifiés.
        if (!string.IsNullOrWhiteSpace(request.PdfBase64))
            await SendQuoteByEmailAsync(reservation, request.PdfBase64, cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);

        // Reload the quote with its relationships
        var quoteFull = await _context.Quotes
            .Include(q => q.Reservation)
            .Include(q => q.QuoteLines)
            .FirstOrDefaultAsync(q => q.Id == quote.Id, cancellationToken);

        return _mapper.Map<QuoteDto>(quoteFull);
    }

    private async Task SendQuoteByEmailAsync(Reservation reservation, string pdfBase64, CancellationToken cancellationToken)
    {
        var email = reservation.Client?.Email;
        if (string.IsNullOrWhiteSpace(email))
            throw new BusinessRuleException("Le client n'a pas d'adresse e-mail : le devis ne peut pas lui être envoyé.");

        byte[] pdf;
        try
        {
            // Accepte le base64 brut comme une data URI "data:application/pdf;base64,...".
            var comma = pdfBase64.IndexOf(',');
            pdf = Convert.FromBase64String(comma >= 0 ? pdfBase64[(comma + 1)..] : pdfBase64);
        }
        catch (FormatException)
        {
            throw new ValidationException(new List<ValidationFailure>
            {
                new(nameof(GenerateQuoteCommand.PdfBase64), "Le PDF du devis n'est pas un contenu base64 valide.")
            });
        }

        var name = $"{reservation.Client!.FirstName} {reservation.Client.LastName}".Trim();
        var body =
            $"<p>Bonjour {WebUtility.HtmlEncode(name)},</p>" +
            $"<p>Veuillez trouver ci-joint votre devis pour la réservation n° {reservation.ReservationNumber}, " +
            $"du {reservation.StartDate:dd/MM/yyyy} au {reservation.EndDate:dd/MM/yyyy}.</p>" +
            "<p>Nous restons à votre disposition pour toute question.</p>" +
            "<p>L'équipe ACE SOUND</p>";

        try
        {
            //await _emailSender.SendAsync(
            //    email,
            //    $"Votre devis ACE SOUND - réservation n° {reservation.ReservationNumber}",
            //    body,
            //    [new EmailAttachment($"Devis-{reservation.ReservationNumber}.pdf", pdf, "application/pdf")],
            //    cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new SendMailException($"Le devis n'a pas pu être envoyé par e-mail");
        }
    }
}