using AceRental.Api.Controllers.v1;
using AceRental.Application.Exceptions;
using AceRental.Application.Reservations.Command;
using AceRental.Application.Reservations.Dtos;
using AceRental.Application.Reservations.Queries;
using AceRental.Domain.Common;
using AceRental.Domain.Entities;
using AceRental.Domain.Enum;
using AceRental.Infrastructure.Persistence;
using AceRental.Infrastructure.Persistence.Repositories;
using AutoMapper;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace AceRental.Tests
{
    public class BasketReservationTests
    {
        private const string ClientEmail = "client@acesound.fr";

        private sealed class TestDatabase : IDisposable
        {
            private readonly SqliteConnection _connection = new("DataSource=:memory:");
            private readonly Mock<ICurrentUserService> _currentUser = new();

            public ApplicationDbContext Context { get; }
            public IMapper Mapper { get; } = new MapperConfiguration(cfg =>
                cfg.AddMaps(typeof(ReservationDetailsDto).Assembly)).CreateMapper();
            public Client Client { get; } = new() { FirstName = "Jean", LastName = "Dupont", Email = ClientEmail };
            public Equipment Speaker { get; } = new() { Reference = "DSR115", Name = "Yamaha DSR115", TotalStock = 4, DailyPriceHT = 40 };

            public TestDatabase(string? email = ClientEmail)
            {
                _currentUser.SetupGet(u => u.Email).Returns(email);
                _currentUser.SetupGet(u => u.UserId).Returns("user-42");
                UseRoles(AceRental.Application.Common.AppRoles.Client);
                _connection.Open();
                var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
                Context = new ApplicationDbContext(options, _currentUser.Object);
                Context.Database.EnsureCreated();

                Context.Clients.Add(Client);
                Context.Equipments.Add(Speaker);
                Context.SaveChanges();
                Context.ChangeTracker.Clear();
            }

            public CreateReservationHandler CreateHandler =>
                new(Context, Mapper, new ReservationEquipmentsRepository(Context), _currentUser.Object);

            public UpdateReservationHandler UpdateHandler =>
                new(Context, Mapper, new ReservationEquipmentsRepository(Context));

            public GetCurrentBasketHandler BasketHandler => new(Context, _currentUser.Object);

            public GetAllReservationsHandle AllHandler => new(Context, Mapper, _currentUser.Object);

            public void UseRoles(params string[] roles) => _currentUser.SetupGet(u => u.Roles).Returns(roles);

            /// <summary>Brouillon B2B saisi par un membre du personnel pour le client de test.</summary>
            public async Task<ReservationDetailsDto> StaffDraft()
            {
                UseRoles("admin");
                try
                {
                    return await CreateHandler.Handle(Basket() with { Workflow = Workflow.B2B, ClientId = Client.Id }, default);
                }
                finally
                {
                    UseRoles(AceRental.Application.Common.AppRoles.Client);
                }
            }

            public DeleteBasketHandler DeleteHandler
            {
                get
                {
                    var mediator = new Mock<IMediator>();
                    mediator
                        .Setup(m => m.Send(It.IsAny<ChangeLogisticStatusCommand>(), It.IsAny<CancellationToken>()))
                        .Returns((ChangeLogisticStatusCommand c, CancellationToken ct) =>
                            new ChangeLogisticStatusHandler(Context, Mapper, mediator.Object).Handle(c, ct));
                    return new DeleteBasketHandler(Context, mediator.Object);
                }
            }

            public CreateReservationCommand Basket(int quantity = 1) => new(
                Guid.Empty,
                new DateTime(2027, 1, 10, 10, 0, 0),
                new DateTime(2027, 1, 12, 10, 0, 0),
                Workflow.B2C,
                [new ReservationEquipmentsCommandeDto { EquipmentId = Speaker.Id, Quantity = quantity }],
                [],
                []);

            public void Dispose()
            {
                Context.Dispose();
                _connection.Dispose();
            }
        }

        [Fact]
        public async Task Create_B2C_WithoutClient_CreatesBasketForCurrentUserClient()
        {
            using var db = new TestDatabase();

            var created = await db.CreateHandler.Handle(db.Basket(), default);

            var reservation = await db.Context.Reservations.SingleAsync();
            Assert.Equal(created.Id, reservation.Id);
            Assert.Equal(LogisticStatus.Basket, reservation.LogisticStatus);
            Assert.Equal(db.Client.Id, reservation.ClientId);
        }

        [Fact]
        public async Task Create_B2C_EmailWithDifferentCase_FindsClient()
        {
            using var db = new TestDatabase("CLIENT@AceSound.fr");

            await db.CreateHandler.Handle(db.Basket(), default);

            Assert.Equal(db.Client.Id, (await db.Context.Reservations.SingleAsync()).ClientId);
        }

        [Theory]
        [InlineData("inconnu@acesound.fr")]
        [InlineData(null)]
        public async Task Create_B2C_NoMatchingClient_ThrowsNotFound(string? email)
        {
            using var db = new TestDatabase(email);

            await Assert.ThrowsAsync<NotFoundException>(() => db.CreateHandler.Handle(db.Basket(), default));
            Assert.Empty(await db.Context.Reservations.ToListAsync());
        }

        [Fact]
        public async Task Update_Basket_ChangesQuantityAndKeepsBasketStatus()
        {
            using var db = new TestDatabase();
            var created = await db.CreateHandler.Handle(db.Basket(), default);
            db.Context.ChangeTracker.Clear();

            await db.UpdateHandler.Handle(new UpdateReservationCommand
            {
                ReservationId = created.Id,
                StartDate = created.StartDate,
                EndDate = created.EndDate,
                Equipments = [new ReservationEquipmentsCommandeDto { EquipmentId = db.Speaker.Id, Quantity = 3 }],
                Packs = [],
                Services = [],
            }, default);

            var reservation = await db.Context.Reservations.Include(r => r.Equipments).SingleAsync();
            Assert.Equal(LogisticStatus.Basket, reservation.LogisticStatus);
            Assert.Equal(3, reservation.Equipments.Single().Quantity);
        }

        [Fact]
        public async Task GetAll_ExposesCreatorAndClientEmail()
        {
            using var db = new TestDatabase();
            var created = await db.CreateHandler.Handle(db.Basket(), default);
            db.Context.ChangeTracker.Clear();

            var reservations = await db.AllHandler.Handle(new GetAllReservationsQuery(), default);

            var mine = reservations.Where(r => r.CreatedBy == "user-42" && r.Client.Email.ToLower() == ClientEmail).ToList();
            Assert.Equal(created.Id, Assert.Single(mine).Id);
        }

        [Fact]
        public async Task Timeline_ListsStatusChangesNewestFirst()
        {
            using var db = new TestDatabase();
            var created = await db.CreateHandler.Handle(db.Basket(), default);
            db.Context.ChangeTracker.Clear();
            await new ChangeLogisticStatusHandler(db.Context, db.Mapper, Mock.Of<IMediator>())
                .Handle(new ChangeLogisticStatusCommand { ReservationId = created.Id, Status = LogisticStatus.Confirmed }, default);
            db.Context.ChangeTracker.Clear();

            var timeline = await new GetReservationTimelineHandler(db.Context)
                .Handle(new GetReservationTimelineQuery(created.Id), default);

            var entry = Assert.Single(timeline);
            Assert.Equal(HistoryType.Logistic, entry.HistoryType);
            Assert.Equal("user-42", entry.User);
            var details = Assert.IsType<System.Text.Json.JsonElement>(entry.Details);
            Assert.Equal("Basket", details.GetProperty("Old").GetString());
            Assert.Equal("Confirmed", details.GetProperty("New").GetString());
        }

        [Fact]
        public async Task Controller_History_ReturnsTimeline()
        {
            var mediator = new Mock<IMediator>();
            var key = Guid.NewGuid();
            mediator.Setup(m => m.Send(It.IsAny<GetReservationTimelineQuery>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<ReservationTimelineDto>());

            Assert.IsType<OkObjectResult>(await new ReservationsController(mediator.Object).History(key));
            mediator.Verify(m => m.Send(It.Is<GetReservationTimelineQuery>(q => q.ReservationId == key), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task CashBalancePayment_OnConfirmedB2C_MarksReservationPaid()
        {
            using var db = new TestDatabase();
            var created = await db.CreateHandler.Handle(db.Basket(), default);
            db.Context.ChangeTracker.Clear();
            await new ChangeLogisticStatusHandler(db.Context, db.Mapper, Mock.Of<IMediator>())
                .Handle(new ChangeLogisticStatusCommand { ReservationId = created.Id, Status = LogisticStatus.Confirmed }, default);
            db.Context.ChangeTracker.Clear();

            var mediator = new Mock<IMediator>();
            mediator.Setup(m => m.Send(It.IsAny<ChangeFinancialStatusCommand>(), It.IsAny<CancellationToken>()))
                .Returns((ChangeFinancialStatusCommand c, CancellationToken ct) =>
                    new ChangeFinancialStatusHandler(db.Context, db.Mapper, mediator.Object).Handle(c, ct));
            var reservation = await db.Context.Reservations.AsNoTracking().SingleAsync();
            var balance = Math.Round(reservation.TotalHT * (1 + reservation.TVA), 2);

            await new AceRental.Application.Payments.Command.CreatePaymentHandler(db.Context, db.Mapper, mediator.Object)
                .Handle(new AceRental.Application.Payments.Command.CreatePaymentCommand(
                    created.Id, balance, DateTime.UtcNow, PaymentMethod.Cash, PaymentType.Balance, null), default);

            var paid = await db.Context.Reservations.Include(r => r.Payments).AsNoTracking().SingleAsync();
            Assert.Equal(FinancialStatus.Paid, paid.FinancialStatus);
            Assert.Equal(LogisticStatus.Confirmed, paid.LogisticStatus);
            Assert.Equal(PaymentMethod.Cash, Assert.Single(paid.Payments).Method);
        }

        // Trois réservations : une active du client, une supprimée du client, une d'un autre client.
        private static async Task<(Guid Active, Guid Deleted, Guid Other)> SeedVisibilityCase(TestDatabase db)
        {
            var active = await db.StaffDraft();
            var deleted = await db.CreateHandler.Handle(db.Basket(), default);
            db.Context.ChangeTracker.Clear();
            await db.DeleteHandler.Handle(new DeleteBasketCommand(deleted.Id), default);

            var otherClient = new Client { FirstName = "Autre", LastName = "Client", Email = "autre@acesound.fr" };
            db.Context.Clients.Add(otherClient);
            await db.Context.SaveChangesAsync();
            var other = await db.CreateHandler.Handle(db.Basket() with { Workflow = Workflow.B2B, ClientId = otherClient.Id }, default);
            db.Context.ChangeTracker.Clear();
            return (active.Id, deleted.Id, other.Id);
        }

        [Fact]
        public async Task GetAll_ClientOnly_SeesOwnReservationsWithoutDeleted()
        {
            using var db = new TestDatabase();
            var (active, _, _) = await SeedVisibilityCase(db);
            db.UseRoles(AceRental.Application.Common.AppRoles.Client);

            var ids = (await db.AllHandler.Handle(new GetAllReservationsQuery(), default)).Select(r => r.Id).ToList();

            Assert.Equal([active], ids);
        }

        [Fact]
        public async Task GetAll_Staff_SeesEveryReservationIncludingDeleted()
        {
            using var db = new TestDatabase();
            var (active, deleted, other) = await SeedVisibilityCase(db);
            db.UseRoles(AceRental.Application.Common.AppRoles.Client, "admin");

            var ids = (await db.AllHandler.Handle(new GetAllReservationsQuery(), default)).Select(r => r.Id).ToList();

            Assert.Equal(3, ids.Count);
            Assert.Contains(active, ids);
            Assert.Contains(deleted, ids);
            Assert.Contains(other, ids);
        }

        [Fact]
        public async Task GenerateQuote_WithPdf_EmailsClientThenSavesQuoteStatus()
        {
            using var db = new TestDatabase();
            var draft = await db.StaffDraft();
            db.Context.ChangeTracker.Clear();
            var sender = new Mock<IEmailSender>();
            var pdf = new byte[] { 0x25, 0x50, 0x44, 0x46 };

            await new AceRental.Application.Quotes.Command.GenerateQuoteHandler(db.Context, db.Mapper, sender.Object)
                .Handle(new AceRental.Application.Quotes.Command.GenerateQuoteCommand
                {
                    ReservationId = draft.Id,
                    PdfBase64 = "data:application/pdf;base64," + Convert.ToBase64String(pdf),
                }, default);

            sender.Verify(s => s.SendAsync(
                ClientEmail,
                It.Is<string>(subject => subject.Contains(draft.ReservationNumber.ToString())),
                It.IsAny<string>(),
                It.Is<IReadOnlyCollection<EmailAttachment>>(files =>
                    files.Single().FileName == $"Devis-{draft.ReservationNumber}.pdf" && files.Single().Content.SequenceEqual(pdf)),
                It.IsAny<CancellationToken>()), Times.Once);
            Assert.Equal(LogisticStatus.Quote, (await db.Context.Reservations.AsNoTracking().SingleAsync()).LogisticStatus);
            Assert.Single(await db.Context.Quotes.ToListAsync());
        }

        [Fact]
        public async Task GenerateQuote_RecordsStatusChangeInHistory()
        {
            using var db = new TestDatabase();
            var draft = await db.StaffDraft();
            db.Context.ChangeTracker.Clear();

            await new AceRental.Application.Quotes.Command.GenerateQuoteHandler(db.Context, db.Mapper, Mock.Of<IEmailSender>())
                .Handle(new AceRental.Application.Quotes.Command.GenerateQuoteCommand { ReservationId = draft.Id }, default);
            db.Context.ChangeTracker.Clear();

            var timeline = await new GetReservationTimelineHandler(db.Context).Handle(new GetReservationTimelineQuery(draft.Id), default);
            var entry = Assert.Single(timeline);
            Assert.Equal(HistoryType.Logistic, entry.HistoryType);
            var details = Assert.IsType<System.Text.Json.JsonElement>(entry.Details);
            Assert.Equal("Draft", details.GetProperty("Old").GetString());
            Assert.Equal("Quote", details.GetProperty("New").GetString());
            Assert.Equal(draft.CurrentVersion + 1, (await db.Context.Reservations.AsNoTracking().SingleAsync()).CurrentVersion);
        }

        [Fact]
        public async Task GenerateQuote_EmailFailure_SavesNothing()
        {
            using var db = new TestDatabase();
            var draft = await db.StaffDraft();
            db.Context.ChangeTracker.Clear();
            var sender = new Mock<IEmailSender>();
            sender.Setup(s => s.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                    It.IsAny<IReadOnlyCollection<EmailAttachment>>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("SMTP indisponible"));
            var handler = new AceRental.Application.Quotes.Command.GenerateQuoteHandler(db.Context, db.Mapper, sender.Object);
            var command = new AceRental.Application.Quotes.Command.GenerateQuoteCommand
            {
                ReservationId = draft.Id,
                PdfBase64 = Convert.ToBase64String([1, 2, 3]),
            };

            var error = await Assert.ThrowsAsync<AceRental.Application.Exceptions.SendMailException>(() => handler.Handle(command, default));

            Assert.Contains("e-mail", error.Message);
            db.Context.ChangeTracker.Clear();
            Assert.Equal(LogisticStatus.Draft, (await db.Context.Reservations.AsNoTracking().SingleAsync()).LogisticStatus);
            Assert.Empty(await db.Context.Quotes.ToListAsync());
            Assert.Empty(await db.Context.ReservationHistorys.ToListAsync());
        }

        [Fact]
        public async Task GenerateQuote_InvalidPdf_ThrowsValidation()
        {
            using var db = new TestDatabase();
            var draft = await db.StaffDraft();
            db.Context.ChangeTracker.Clear();
            var handler = new AceRental.Application.Quotes.Command.GenerateQuoteHandler(db.Context, db.Mapper, Mock.Of<IEmailSender>());

            await Assert.ThrowsAsync<AceRental.Application.Exceptions.ValidationException>(() => handler.Handle(
                new AceRental.Application.Quotes.Command.GenerateQuoteCommand { ReservationId = draft.Id, PdfBase64 = "pas du base64 !" },
                default));
        }

        [Fact]
        public async Task CurrentBasket_ReturnsBasketOfCurrentUser()
        {
            using var db = new TestDatabase();
            var created = await db.CreateHandler.Handle(db.Basket(), default);

            Assert.Equal(created.Id, await db.BasketHandler.Handle(new GetCurrentBasketQuery(), default));
        }

        [Fact]
        public async Task CurrentBasket_NoBasketOrOtherUser_ReturnsNull()
        {
            using var db = new TestDatabase();
            Assert.Null(await db.BasketHandler.Handle(new GetCurrentBasketQuery(), default));

            using var other = new TestDatabase("autre@acesound.fr");
            Assert.Null(await other.BasketHandler.Handle(new GetCurrentBasketQuery(), default));
        }

        [Fact]
        public async Task Delete_Basket_SoftDeletesReservation()
        {
            using var db = new TestDatabase();
            var created = await db.CreateHandler.Handle(db.Basket(), default);
            db.Context.ChangeTracker.Clear();

            Assert.True(await db.DeleteHandler.Handle(new DeleteBasketCommand(created.Id), default));

            Assert.Empty(await db.Context.Reservations.ToListAsync());
            Assert.Null(await db.BasketHandler.Handle(new GetCurrentBasketQuery(), default));
        }

        [Fact]
        public async Task Delete_NotABasket_ThrowsBusinessRule()
        {
            using var db = new TestDatabase();
            var created = await db.StaffDraft();
            db.Context.ChangeTracker.Clear();
            await new ChangeLogisticStatusHandler(db.Context, db.Mapper, Mock.Of<IMediator>())
                .Handle(new ChangeLogisticStatusCommand { ReservationId = created.Id, Status = LogisticStatus.Confirmed }, default);
            db.Context.ChangeTracker.Clear();

            await Assert.ThrowsAsync<BusinessRuleException>(() => db.DeleteHandler.Handle(new DeleteBasketCommand(created.Id), default));
            Assert.Single(await db.Context.Reservations.ToListAsync());
        }

        [Theory]
        [InlineData(Workflow.B2C)]
        [InlineData(Workflow.B2B)]
        public async Task Create_ByStaff_StartsAsDraftWhateverTheWorkflow(Workflow workflow)
        {
            using var db = new TestDatabase();
            db.UseRoles("admin");

            await db.CreateHandler.Handle(db.Basket() with { Workflow = workflow }, default);

            var reservation = await db.Context.Reservations.SingleAsync();
            Assert.Equal(LogisticStatus.Draft, reservation.LogisticStatus);
            Assert.Equal(workflow, reservation.Workflow);
        }

        [Fact]
        public async Task Create_ByClient_AlwaysStartsAsB2CBasket()
        {
            using var db = new TestDatabase();

            await db.CreateHandler.Handle(db.Basket() with { Workflow = Workflow.B2B }, default);

            var reservation = await db.Context.Reservations.SingleAsync();
            Assert.Equal(LogisticStatus.Basket, reservation.LogisticStatus);
            Assert.Equal(Workflow.B2C, reservation.Workflow);
        }

        [Fact]
        public async Task Staff_CartIsOwnDraft_EditableAndDeletable()
        {
            using var db = new TestDatabase();
            db.UseRoles("admin");
            var created = await db.CreateHandler.Handle(db.Basket(), default);
            db.Context.ChangeTracker.Clear();

            Assert.Equal(created.Id, await db.BasketHandler.Handle(new GetCurrentBasketQuery(), default));

            await db.UpdateHandler.Handle(new UpdateReservationCommand
            {
                ReservationId = created.Id,
                StartDate = created.StartDate,
                EndDate = created.EndDate,
                Equipments = [new ReservationEquipmentsCommandeDto { EquipmentId = db.Speaker.Id, Quantity = 2 }],
                Packs = [],
                Services = [],
            }, default);
            db.Context.ChangeTracker.Clear();

            Assert.True(await db.DeleteHandler.Handle(new DeleteBasketCommand(created.Id), default));
            Assert.Null(await db.BasketHandler.Handle(new GetCurrentBasketQuery(), default));
        }

        [Fact]
        public async Task Delete_Unknown_ThrowsNotFound()
        {
            using var db = new TestDatabase();

            await Assert.ThrowsAsync<NotFoundException>(() => db.DeleteHandler.Handle(new DeleteBasketCommand(Guid.NewGuid()), default));
        }

        [Fact]
        public async Task Controller_BasketAndDelete_ReturnExpectedResults()
        {
            var mediator = new Mock<IMediator>();
            var basketId = Guid.NewGuid();
            mediator.Setup(m => m.Send(It.IsAny<GetCurrentBasketQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(basketId);
            mediator.Setup(m => m.Send(It.IsAny<DeleteBasketCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
            var controller = new ReservationsController(mediator.Object);

            var basket = Assert.IsType<OkObjectResult>(await controller.Basket());
            Assert.Equal(basketId, basket.Value);
            Assert.IsType<NoContentResult>(await controller.Delete(basketId));
            mediator.Verify(m => m.Send(It.Is<DeleteBasketCommand>(c => c.ReservationId == basketId), It.IsAny<CancellationToken>()), Times.Once);

            mediator.Setup(m => m.Send(It.IsAny<GetCurrentBasketQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync((Guid?)null);
            Assert.IsType<NoContentResult>(await controller.Basket());
        }
    }
}
