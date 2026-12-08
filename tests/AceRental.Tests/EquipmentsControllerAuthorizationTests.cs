using System.Reflection;
using AceRental.Api.Controllers.v1;
using Microsoft.AspNetCore.Authorization;

namespace AceRental.Tests
{
    public class EquipmentsControllerAuthorizationTests
    {
        private static IEnumerable<MethodInfo> Actions(string name) =>
            typeof(EquipmentsController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.Name == name);

        [Fact]
        public void Controller_RequiresAuthorizationByDefault()
        {
            Assert.NotNull(typeof(EquipmentsController).GetCustomAttribute<AuthorizeAttribute>());
        }

        [Fact]
        public void ReadActions_ArePublic()
        {
            var gets = Actions(nameof(EquipmentsController.Get)).ToList();

            Assert.Equal(2, gets.Count);
            Assert.All(gets, m => Assert.NotNull(m.GetCustomAttribute<AllowAnonymousAttribute>()));
        }

        [Fact]
        public void WriteAndAvailabilityActions_StayProtected()
        {
            Assert.All(
                Actions(nameof(EquipmentsController.Post)).Concat(Actions(nameof(EquipmentsController.Availability))),
                m => Assert.Null(m.GetCustomAttribute<AllowAnonymousAttribute>()));
        }

        private static IEnumerable<MethodInfo> PackActions(string name) =>
            typeof(PacksController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.Name == name);

        [Fact]
        public void Packs_ReadActionsArePublic_WriteActionsStayProtected()
        {
            Assert.NotNull(typeof(PacksController).GetCustomAttribute<AuthorizeAttribute>());

            var gets = PackActions(nameof(PacksController.Get)).ToList();
            Assert.Equal(2, gets.Count);
            Assert.All(gets, m => Assert.NotNull(m.GetCustomAttribute<AllowAnonymousAttribute>()));

            Assert.All(
                PackActions(nameof(PacksController.Post))
                    .Concat(PackActions(nameof(PacksController.Patch)))
                    .Concat(PackActions(nameof(PacksController.Availability))),
                m => Assert.Null(m.GetCustomAttribute<AllowAnonymousAttribute>()));
        }
    }
}
