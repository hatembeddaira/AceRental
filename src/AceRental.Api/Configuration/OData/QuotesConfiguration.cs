using AceRental.Application.Payments.Dtos;
using AceRental.Application.Quotes.Dtos;
using AceRental.Application.Reservations.Dtos;
using Asp.Versioning;
using Asp.Versioning.OData;
using Microsoft.OData.ModelBuilder;

namespace AceRental.Api.Configuration.OData
{
    public class QuotesConfiguration : IModelConfiguration
    {
        public void Apply(ODataModelBuilder builder, ApiVersion apiVersion, string? routePrefix)
        {
            if (builder is null)
            {
                return;
            }

            if (apiVersion == ApiVersions.V1)
            {
                var dto = builder.EntitySet<QuoteDto>("Quotes").EntityType;
                dto.HasKey(e => e.Id);
                dto.HasMany(q => q.QuoteLines).Name = "QuoteLines";
                dto.HasRequired(q => q.Reservation);
            }
        }
    }
}