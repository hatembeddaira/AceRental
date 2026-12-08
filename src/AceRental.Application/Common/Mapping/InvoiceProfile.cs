using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AceRental.Application.Invoices.Dtos;
using AceRental.Domain.Entities;
using AutoMapper;

namespace AceRental.Application.Common.Mapping
{
    public class InvoiceProfile : Profile
    {
        /// <inheritdoc/>
        public InvoiceProfile()
        {
            CreateMap<Invoice, InvoiceDto>()
                .ForMember(dest => dest.Id, opt => opt.MapFrom(source => source.Id))
                .ForMember(dest => dest.InvoiceNumber, opt => opt.MapFrom(source => source.InvoiceNumber))
                .ForMember(dest => dest.AmountHT, opt => opt.MapFrom(source => source.AmountHT))
                .ForMember(dest => dest.TVA, opt => opt.MapFrom(source => source.TVA))
                .ForMember(dest => dest.IsPaid, opt => opt.MapFrom(source => source.IsPaid))
                .ForMember(dest => dest.ReservationId, opt => opt.MapFrom(source => source.ReservationId))
                .ForMember(dest => dest.Reservation, opt => opt.MapFrom(source => source.Reservation))
                .ForMember(dest => dest.Payments, opt => opt.MapFrom(source => source.Payments))
                .ForMember(dest => dest.InvoiceLines, opt => opt.MapFrom(source => source.InvoiceLines))
                .ReverseMap()
                // La date de création est fixée par le DbContext, jamais par le DTO.
                .ForMember(dest => dest.CreatedAt, opt => opt.Ignore());
        }
    }
}
 