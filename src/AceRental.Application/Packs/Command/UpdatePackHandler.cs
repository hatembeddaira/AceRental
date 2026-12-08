using AceRental.Application.Exceptions;
using AceRental.Domain.Entities;
using AceRental.Infrastructure.Persistence;
using FluentValidation.Results;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AceRental.Application.Packs.Command;

public class UpdatePackHandler : IRequestHandler<UpdatePackCommand, bool>
{
    private readonly IApplicationDbContext _context;

    public UpdatePackHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdatePackCommand request, CancellationToken cancellationToken)
    {
        Validate(request);

        var pack = await _context.Packs.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException(nameof(Pack), request.Id);

        if (!string.IsNullOrEmpty(request.Reference))
            pack.Reference = request.Reference;

        if (!string.IsNullOrEmpty(request.Name))
            pack.Name = request.Name;

        if (request.Description != null)
            pack.Description = request.Description;

        if (request.DailyPriceHT != null)
            pack.DailyPriceHT = request.DailyPriceHT.Value;

        if (request.Items != null)
            await ReplaceItemsAsync(pack, request.Items, cancellationToken);

        return await _context.SaveChangesAsync(cancellationToken) > 0;
    }

    private async Task ReplaceItemsAsync(Pack pack, List<Dtos.PackItemDto> wantedItems, CancellationToken cancellationToken)
    {
        // Les lignes retirées sont supprimées logiquement mais gardent leur clé (équipement, pack) :
        // il faut donc les retrouver pour les réactiver au lieu d'en créer de nouvelles.
        var existingItems = await _context.PackItems
            .IgnoreQueryFilters()
            .Where(i => i.PackId == pack.Id)
            .ToListAsync(cancellationToken);

        foreach (var wanted in wantedItems)
        {
            var totalStock = (await _context.Equipments.FindAsync([wanted.EquipmentId], cancellationToken))?.TotalStock ?? 0;
            if (totalStock < wanted.Quantity)
                throw new UnavailableQuantityException(wanted.EquipmentId);

            var current = existingItems.FirstOrDefault(i => i.EquipmentId == wanted.EquipmentId);
            if (current is null)
            {
                pack.Items.Add(new PackItem
                {
                    PackId = pack.Id,
                    EquipmentId = wanted.EquipmentId,
                    Quantity = wanted.Quantity
                });
                continue;
            }

            if (current.IsDeleted)
                current.Restore();
            current.Quantity = wanted.Quantity;
        }

        var wantedIds = wantedItems.Select(i => i.EquipmentId).ToHashSet();
        foreach (var removed in existingItems.Where(i => !i.IsDeleted && !wantedIds.Contains(i.EquipmentId)))
            _context.PackItems.Remove(removed);
    }

    private static void Validate(UpdatePackCommand request)
    {
        var failures = new List<ValidationFailure>();

        if (request.DailyPriceHT < 0)
            failures.Add(new ValidationFailure(nameof(request.DailyPriceHT), "Le prix doit être positif."));

        if (request.Items != null)
        {
            if (request.Items.Count == 0)
                failures.Add(new ValidationFailure(nameof(request.Items), "Un pack doit contenir au moins un équipement."));
            if (request.Items.Any(i => i.Quantity < 1))
                failures.Add(new ValidationFailure(nameof(request.Items), "La quantité de chaque équipement doit être d'au moins 1."));
            if (request.Items.GroupBy(i => i.EquipmentId).Any(g => g.Count() > 1))
                failures.Add(new ValidationFailure(nameof(request.Items), "Un équipement ne peut apparaître qu'une fois dans un pack."));
        }

        if (failures.Count > 0)
            throw new ValidationException(failures);
    }
}
