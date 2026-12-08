using AceRental.Api.Controllers.v1;
using AceRental.Application.Clients.Command;
using AceRental.Application.Exceptions;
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
    public class EnsureCurrentClientTests
    {
        private sealed class TestDatabase : IDisposable
        {
            private readonly SqliteConnection _connection = new("DataSource=:memory:");
            private readonly Mock<ICurrentUserService> _currentUser = new();

            public ApplicationDbContext Context { get; }

            public TestDatabase(string? email, string? name)
            {
                _currentUser.SetupGet(u => u.Email).Returns(email);
                _currentUser.SetupGet(u => u.UserName).Returns(name);
                _connection.Open();
                var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
                Context = new ApplicationDbContext(options, new Mock<ICurrentUserService>().Object);
                Context.Database.EnsureCreated();
            }

            public Task<Guid> Ensure() =>
                new EnsureCurrentClientHandler(Context, _currentUser.Object).Handle(new EnsureCurrentClientCommand(), default);

            public void Dispose()
            {
                Context.Dispose();
                _connection.Dispose();
            }
        }

        [Fact]
        public async Task Ensure_NewUser_CreatesClientFromTokenClaims()
        {
            using var db = new TestDatabase("jean.dupont@acesound.fr", "Jean Dupont de la Tour");

            var id = await db.Ensure();

            var client = await db.Context.Clients.SingleAsync();
            Assert.Equal(id, client.Id);
            Assert.Equal("jean.dupont@acesound.fr", client.Email);
            Assert.Equal("Jean", client.FirstName);
            Assert.Equal("Dupont de la Tour", client.LastName);
        }

        [Fact]
        public async Task Ensure_ExistingClientWithDifferentCase_ReturnsItWithoutDuplicate()
        {
            using var db = new TestDatabase("CLIENT@AceSound.fr", "Client");
            var existing = new Client { FirstName = "Jean", LastName = "Dupont", Email = "client@acesound.fr" };
            db.Context.Clients.Add(existing);
            await db.Context.SaveChangesAsync();

            Assert.Equal(existing.Id, await db.Ensure());
            Assert.Equal(existing.Id, await db.Ensure());
            Assert.Single(await db.Context.Clients.ToListAsync());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("hatem@acesound.fr")]
        public async Task Ensure_NoUsableName_UsesEmailLocalPart(string? name)
        {
            using var db = new TestDatabase("hatem@acesound.fr", name);

            await db.Ensure();

            var client = await db.Context.Clients.SingleAsync();
            Assert.Equal("hatem", client.FirstName);
            Assert.Equal(string.Empty, client.LastName);
        }

        [Fact]
        public async Task Ensure_NoEmail_ThrowsNotFound()
        {
            using var db = new TestDatabase(null, "Jean");

            await Assert.ThrowsAsync<NotFoundException>(db.Ensure);
            Assert.Empty(await db.Context.Clients.ToListAsync());
        }

        [Fact]
        public async Task Controller_Me_ReturnsClientId()
        {
            var mediator = new Mock<IMediator>();
            var clientId = Guid.NewGuid();
            mediator.Setup(m => m.Send(It.IsAny<EnsureCurrentClientCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(clientId);

            var result = Assert.IsType<CreatedResult>(await new ClientsController(mediator.Object).Me());

            Assert.Equal(clientId, result.Value);
            Assert.Equal($"/api/v1/Clients({clientId})", result.Location);
        }
    }
}
