using AceRental.Api.Controllers.v1;
using AceRental.Application.Exceptions;
using AceRental.Application.Newsletter.Command;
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
    public class NewsletterTests
    {
        private sealed class TestDatabase : IDisposable
        {
            private readonly SqliteConnection _connection = new("DataSource=:memory:");

            public ApplicationDbContext Context { get; }

            public TestDatabase()
            {
                _connection.Open();
                var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                    .UseSqlite(_connection)
                    .Options;
                Context = new ApplicationDbContext(options, new Mock<ICurrentUserService>().Object);
                Context.Database.EnsureCreated();
            }

            public void Dispose()
            {
                Context.Dispose();
                _connection.Dispose();
            }
        }

        [Fact]
        public async Task Subscribe_NewEmail_CreatesActiveSubscriberWithNormalizedEmail()
        {
            using var db = new TestDatabase();
            var handler = new SubscribeToNewsletterHandler(db.Context);

            await handler.Handle(new SubscribeToNewsletterCommand("  John.Doe@Example.COM "), default);

            var subscriber = await db.Context.NewsletterSubscribers.SingleAsync();
            Assert.Equal("john.doe@example.com", subscriber.Email);
            Assert.True(subscriber.IsActive);
            Assert.Null(subscriber.UnsubscribedAt);
        }

        [Fact]
        public async Task Subscribe_AlreadySubscribedEmail_DoesNotCreateDuplicate()
        {
            using var db = new TestDatabase();
            var handler = new SubscribeToNewsletterHandler(db.Context);

            await handler.Handle(new SubscribeToNewsletterCommand("john@example.com"), default);
            await handler.Handle(new SubscribeToNewsletterCommand("JOHN@example.com"), default);

            Assert.Equal(1, await db.Context.NewsletterSubscribers.CountAsync());
        }

        [Fact]
        public async Task Subscribe_UnsubscribedEmail_ReactivatesSameSubscriber()
        {
            using var db = new TestDatabase();
            var subscriber = new NewsletterSubscriber
            {
                Email = "john@example.com",
                IsActive = false,
                UnsubscribedAt = DateTime.UtcNow.AddDays(-1)
            };
            var token = subscriber.UnsubscribeToken;
            db.Context.NewsletterSubscribers.Add(subscriber);
            await db.Context.SaveChangesAsync();

            await new SubscribeToNewsletterHandler(db.Context)
                .Handle(new SubscribeToNewsletterCommand("john@example.com"), default);

            var reloaded = await db.Context.NewsletterSubscribers.SingleAsync();
            Assert.True(reloaded.IsActive);
            Assert.Null(reloaded.UnsubscribedAt);
            Assert.Equal(token, reloaded.UnsubscribeToken);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("not-an-email")]
        [InlineData("john@localhost")]
        [InlineData("John <john@example.com>")]
        public async Task Subscribe_InvalidEmail_ThrowsValidationException(string email)
        {
            using var db = new TestDatabase();
            var handler = new SubscribeToNewsletterHandler(db.Context);

            var exception = await Assert.ThrowsAsync<AceRental.Application.Exceptions.ValidationException>(
                () => handler.Handle(new SubscribeToNewsletterCommand(email), default));

            Assert.Contains(nameof(SubscribeToNewsletterCommand.Email), exception.Errors.Keys);
            Assert.Empty(db.Context.NewsletterSubscribers);
        }

        [Fact]
        public async Task Subscribe_TooLongEmail_ThrowsValidationException()
        {
            using var db = new TestDatabase();
            var email = new string('a', 250) + "@example.com";

            await Assert.ThrowsAsync<AceRental.Application.Exceptions.ValidationException>(
                () => new SubscribeToNewsletterHandler(db.Context).Handle(new SubscribeToNewsletterCommand(email), default));
        }

        [Fact]
        public async Task Unsubscribe_ValidToken_DeactivatesSubscriber()
        {
            using var db = new TestDatabase();
            var subscriber = new NewsletterSubscriber { Email = "john@example.com" };
            db.Context.NewsletterSubscribers.Add(subscriber);
            await db.Context.SaveChangesAsync();

            await new UnsubscribeFromNewsletterHandler(db.Context)
                .Handle(new UnsubscribeFromNewsletterCommand(subscriber.UnsubscribeToken), default);

            var reloaded = await db.Context.NewsletterSubscribers.SingleAsync();
            Assert.False(reloaded.IsActive);
            Assert.NotNull(reloaded.UnsubscribedAt);
        }

        [Fact]
        public async Task Unsubscribe_UnknownToken_ThrowsNotFoundException()
        {
            using var db = new TestDatabase();

            await Assert.ThrowsAsync<NotFoundException>(
                () => new UnsubscribeFromNewsletterHandler(db.Context)
                    .Handle(new UnsubscribeFromNewsletterCommand(Guid.NewGuid()), default));
        }

        [Fact]
        public async Task Controller_Subscribe_SendsCommandAndReturnsNoContent()
        {
            var mediator = new Mock<IMediator>();
            var controller = new NewsletterController(mediator.Object);
            var command = new SubscribeToNewsletterCommand("john@example.com");

            var result = await controller.Subscribe(command);

            Assert.IsType<NoContentResult>(result);
            mediator.Verify(m => m.Send(command, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Controller_Unsubscribe_SendsCommandAndReturnsNoContent()
        {
            var mediator = new Mock<IMediator>();
            var controller = new NewsletterController(mediator.Object);
            var command = new UnsubscribeFromNewsletterCommand(Guid.NewGuid());

            var result = await controller.Unsubscribe(command);

            Assert.IsType<NoContentResult>(result);
            mediator.Verify(m => m.Send(command, It.IsAny<CancellationToken>()), Times.Once);
        }
    }
}
