using AceRental.Application.Common;
using AceRental.Application.Reservations.Queries;
using AceRental.Domain.Common;
using AceRental.Domain.Enum;
using Moq;

namespace AceRental.Tests
{
    public class NextStatusesTests
    {
        private static Task<NextStatusesDto> Next(LogisticStatus log, FinancialStatus fin, Workflow workflow, params string[] roles)
        {
            var user = new Mock<ICurrentUserService>();
            user.SetupGet(u => u.Roles).Returns(roles);
            return new GetNextStatusesHandler(user.Object).Handle(new GetNextStatusesQuery(log, fin, workflow), default);
        }

        [Fact]
        public async Task Staff_Draft_CanQuoteConfirmCancelOrDelete()
        {
            var next = await Next(LogisticStatus.Draft, FinancialStatus.Unpaid, Workflow.B2C, "admin");

            Assert.Equal(
                [LogisticStatus.Deleted, LogisticStatus.Quote, LogisticStatus.Cancelled, LogisticStatus.Confirmed],
                next.LogisticStatuses);
            Assert.True(next.Editable);
            Assert.Null(next.PaymentType);
        }

        [Fact]
        public async Task Client_Basket_CanConfirmOrDelete()
        {
            var next = await Next(LogisticStatus.Basket, FinancialStatus.Unpaid, Workflow.B2C, AppRoles.Client);

            Assert.Equal([LogisticStatus.Deleted, LogisticStatus.Confirmed], next.LogisticStatuses);
            Assert.True(next.Editable);
        }

        [Theory]
        [InlineData(AppRoles.Client, LogisticStatus.Basket)]
        [InlineData("admin", LogisticStatus.Draft)]
        public async Task Cancelled_B2C_ReturnsToBasketForClientAndDraftForStaff(string role, LogisticStatus expected)
        {
            var next = await Next(LogisticStatus.Cancelled, FinancialStatus.Unpaid, Workflow.B2C, role);

            Assert.Equal([expected], next.LogisticStatuses);
            Assert.False(next.Editable);
        }

        [Fact]
        public async Task Client_DoesNotSeeLogisticSteps()
        {
            var next = await Next(LogisticStatus.Confirmed, FinancialStatus.Paid, Workflow.B2C, AppRoles.Client);

            Assert.Equal([LogisticStatus.Cancelled], next.LogisticStatuses);
        }

        [Theory]
        [InlineData(Workflow.B2C, LogisticStatus.Confirmed, FinancialStatus.Unpaid, PaymentType.Balance)]
        [InlineData(Workflow.B2B, LogisticStatus.Confirmed, FinancialStatus.Unpaid, PaymentType.Deposit)]
        [InlineData(Workflow.B2B, LogisticStatus.Checked, FinancialStatus.RentalInvoiced, PaymentType.Balance)]
        [InlineData(Workflow.B2C, LogisticStatus.Damaged, FinancialStatus.RepairRentalInvoiced, PaymentType.Balance)]
        public async Task PaymentType_FollowsFinancialRules(Workflow workflow, LogisticStatus log, FinancialStatus fin, PaymentType expected)
        {
            Assert.Equal(expected, (await Next(log, fin, workflow, "admin")).PaymentType);
        }

        [Fact]
        public async Task Draft_CannotPay()
        {
            Assert.Null((await Next(LogisticStatus.Draft, FinancialStatus.Unpaid, Workflow.B2B, "admin")).PaymentType);
        }
    }
}
