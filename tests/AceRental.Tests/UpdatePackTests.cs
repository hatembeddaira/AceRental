using AceRental.Api.Controllers.v1;
using AceRental.Application.Exceptions;
using AceRental.Application.Packs.Command;
using AceRental.Application.Packs.Dtos;
using AceRental.Domain.Common;
using AceRental.Domain.Entities;
using AceRental.Infrastructure.Persistence;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace AceRental.Tests
{
    public class UpdatePackTests
    {
        private sealed class TestDatabase : IDisposable
        {
            private readonly SqliteConnection _connection = new("DataSource=:memory:");

            public ApplicationDbContext Context { get; }
            public Equipment Console { get; } = new() { Reference = "M32R", Name = "Midas M32R", TotalStock = 3 };
            public Equipment Speaker { get; } = new() { Reference = "DSR115", Name = "Yamaha DSR115", TotalStock = 4 };
            public Pack Pack { get; } = new() { Reference = "PK1", Name = "Pack DO", DailyPriceHT = 100 };

            public TestDatabase()
            {
                _connection.Open();
                var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
                Context = new ApplicationDbContext(options, new Mock<ICurrentUserService>().Object);
                Context.Database.EnsureCreated();

                Context.Equipments.AddRange(Console, Speaker);
                Pack.Items.Add(new PackItem { PackId = Pack.Id, EquipmentId = Console.Id, Quantity = 1 });
                Context.Packs.Add(Pack);
                Context.SaveChanges();
                Context.ChangeTracker.Clear();
            }

            public UpdatePackHandler Handler => new(Context);

            public Task<List<PackItem>> ActiveItems() =>
                Context.PackItems.Where(i => i.PackId == Pack.Id).ToListAsync();

            public void Dispose()
            {
                Context.Dispose();
                _connection.Dispose();
            }
        }

        private static PackItemDto Item(Guid equipmentId, int quantity) =>
            new() { EquipmentId = equipmentId, Quantity = quantity };

        [Fact]
        public async Task Update_OnlyFields_KeepsItems()
        {
            using var db = new TestDatabase();

            var result = await db.Handler.Handle(
                new UpdatePackCommand { Id = db.Pack.Id, Name = "Pack DO v2", DailyPriceHT = 120 }, default);

            Assert.True(result);
            var pack = await db.Context.Packs.SingleAsync();
            Assert.Equal("Pack DO v2", pack.Name);
            Assert.Equal("PK1", pack.Reference);
            Assert.Equal(120, pack.DailyPriceHT);
            Assert.Single(await db.ActiveItems());
        }

        [Fact]
        public async Task Update_Items_AddsChangesAndRemoves()
        {
            using var db = new TestDatabase();

            await db.Handler.Handle(new UpdatePackCommand
            {
                Id = db.Pack.Id,
                Items = [Item(db.Speaker.Id, 2)]
            }, default);

            var items = await db.ActiveItems();
            var only = Assert.Single(items);
            Assert.Equal(db.Speaker.Id, only.EquipmentId);
            Assert.Equal(2, only.Quantity);
        }

        [Fact]
        public async Task Update_Items_ChangesQuantityOfExistingItem()
        {
            using var db = new TestDatabase();

            await db.Handler.Handle(new UpdatePackCommand
            {
                Id = db.Pack.Id,
                Items = [Item(db.Console.Id, 3)]
            }, default);

            var only = Assert.Single(await db.ActiveItems());
            Assert.Equal(3, only.Quantity);
        }

        [Fact]
        public async Task Update_Items_ReactivatesPreviouslyRemovedItem()
        {
            using var db = new TestDatabase();
            await db.Handler.Handle(new UpdatePackCommand { Id = db.Pack.Id, Items = [Item(db.Speaker.Id, 1)] }, default);
            Assert.DoesNotContain(await db.ActiveItems(), i => i.EquipmentId == db.Console.Id);

            await db.Handler.Handle(new UpdatePackCommand
            {
                Id = db.Pack.Id,
                Items = [Item(db.Console.Id, 2), Item(db.Speaker.Id, 1)]
            }, default);

            var items = await db.ActiveItems();
            Assert.Equal(2, items.Count);
            Assert.Equal(2, items.Single(i => i.EquipmentId == db.Console.Id).Quantity);
            Assert.Equal(2, await db.Context.PackItems.IgnoreQueryFilters().CountAsync());
        }

        [Fact]
        public async Task Update_Items_BeyondStock_ThrowsUnavailableQuantity()
        {
            using var db = new TestDatabase();

            await Assert.ThrowsAsync<UnavailableQuantityException>(() => db.Handler.Handle(
                new UpdatePackCommand { Id = db.Pack.Id, Items = [Item(db.Console.Id, 99)] }, default));
        }

        [Fact]
        public async Task Update_UnknownPack_ThrowsNotFound()
        {
            using var db = new TestDatabase();

            await Assert.ThrowsAsync<NotFoundException>(() => db.Handler.Handle(
                new UpdatePackCommand { Id = Guid.NewGuid(), Name = "x" }, default));
        }

        [Fact]
        public async Task Update_InvalidItems_ThrowsValidationAndChangesNothing()
        {
            using var db = new TestDatabase();
            var invalid = new[]
            {
                new UpdatePackCommand { Id = db.Pack.Id, Items = [] },
                new UpdatePackCommand { Id = db.Pack.Id, Items = [Item(db.Console.Id, 0)] },
                new UpdatePackCommand { Id = db.Pack.Id, Items = [Item(db.Console.Id, 1), Item(db.Console.Id, 2)] },
                new UpdatePackCommand { Id = db.Pack.Id, DailyPriceHT = -1 },
            };

            foreach (var command in invalid)
                await Assert.ThrowsAsync<AceRental.Application.Exceptions.ValidationException>(
                    () => db.Handler.Handle(command, default));

            Assert.Equal(1, (await db.ActiveItems()).Single().Quantity);
        }

        [Fact]
        public async Task Controller_Patch_SetsKeyAndReturnsOk()
        {
            var mediator = new Mock<IMediator>();
            mediator.Setup(m => m.Send(It.IsAny<UpdatePackCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
            var controller = new PacksController(mediator.Object);
            var key = Guid.NewGuid();

            var result = await controller.Patch(key, new UpdatePackCommand { Name = "x" });

            Assert.IsType<OkObjectResult>(result);
            mediator.Verify(m => m.Send(It.Is<UpdatePackCommand>(c => c.Id == key), It.IsAny<CancellationToken>()), Times.Once);
        }
    }
}
