using System.Text.Json.Serialization;
using AceRental.Application.Packs.Dtos;
using MediatR;

namespace AceRental.Application.Packs.Command;

public record UpdatePackCommand : IRequest<bool>
{
    [JsonIgnore]
    public Guid Id { get; set; }
    public string? Reference { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
    public decimal? DailyPriceHT { get; set; }
    // Quand elle est renseignée, la liste remplace la composition actuelle du pack.
    public List<PackItemDto>? Items { get; set; }
}
