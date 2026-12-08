using AceRental.Application.Common;
using AceRental.Application.Reservations.Dtos;
using AceRental.Domain.Common;
using AceRental.Domain.Entities;
using AceRental.Domain.Enum;
using AceRental.Infrastructure.Persistence;
using AutoMapper;
using AutoMapper.QueryableExtensions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AceRental.Application.Reservations.Queries
{
    public class GetAllReservationsHandle : IRequestHandler<GetAllReservationsQuery, IQueryable<ReservationDetailsDto>>
    {
        private readonly IApplicationDbContext _context;
        private readonly IMapper _mapper;
        private readonly ICurrentUserService _currentUser;

        public GetAllReservationsHandle(IApplicationDbContext context, IMapper mapper, ICurrentUserService currentUser)
        {
            _context = context;
            _mapper = mapper;
            _currentUser = currentUser;
        }

        public async Task<IQueryable<ReservationDetailsDto>> Handle(GetAllReservationsQuery request, CancellationToken cancellationToken)
        {
            // Le personnel voit tout, réservations supprimées comprises.
            IQueryable<Reservation> reservations = _context.Reservations.IgnoreQueryFilters();

            // Un simple client ne voit que ses propres réservations (par e-mail), jamais celles supprimées.
            if (_currentUser.IsClientOnly())
            {
                var email = _currentUser.Email?.Trim().ToLower() ?? string.Empty;
                reservations = reservations.Where(r =>
                    !r.IsDeleted
                    && r.LogisticStatus != LogisticStatus.Deleted
                    && r.Client.Email.ToLower() == email);
            }

            return reservations
                .Include(r => r.Equipments)
                .Include(r => r.Packs)
                .Include(r => r.Services)
                .Include(r => r.Invoices)
                .Include(r => r.Quotes)
                .Include(r => r.Payments)
                .Include(r => r.Client)
                .AsNoTracking()
                .ProjectTo<ReservationDetailsDto>(_mapper.ConfigurationProvider);
        }
    }
}