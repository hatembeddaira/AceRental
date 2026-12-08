using AceRental.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace AceRental.Tests
{
    public class DatabaseProviderTests
    {
        private static IConfiguration CreateConfiguration(bool withSqlite = true, bool withSqlServer = true)
        {
            var values = new Dictionary<string, string?>();
            if (withSqlite)
                values["ConnectionStrings:SqliteConnection"] = "Data Source=test.db";
            if (withSqlServer)
                values["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=Test;Trusted_Connection=True;";
            return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        }

        private static string? ProviderFor(bool isDevelopment, IConfiguration configuration)
        {
            var builder = new DbContextOptionsBuilder<ApplicationDbContext>();
            DatabaseProvider.Configure(builder, configuration, isDevelopment);
            using var context = new ApplicationDbContext(builder.Options);
            return context.Database.ProviderName;
        }

        [Theory]
        [InlineData("Development", true)]
        [InlineData("development", true)]
        [InlineData("Production", false)]
        [InlineData("Staging", false)]
        [InlineData(null, false)]
        public void IsDevelopment_MatchesOnlyDevelopment(string? environmentName, bool expected)
        {
            Assert.Equal(expected, DatabaseProvider.IsDevelopment(environmentName));
        }

        [Fact]
        public void Configure_InDevelopment_UsesSqlite()
        {
            Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", ProviderFor(true, CreateConfiguration()));
        }

        [Fact]
        public void Configure_OutsideDevelopment_UsesSqlServer()
        {
            Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", ProviderFor(false, CreateConfiguration()));
        }

        [Fact]
        public void Configure_InDevelopmentWithoutSqliteConnection_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(
                () => ProviderFor(true, CreateConfiguration(withSqlite: false)));

            Assert.Contains(DatabaseProvider.SqliteConnectionName, exception.Message);
        }

        [Fact]
        public void Configure_OutsideDevelopmentWithoutSqlServerConnection_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(
                () => ProviderFor(false, CreateConfiguration(withSqlServer: false)));

            Assert.Contains(DatabaseProvider.SqlServerConnectionName, exception.Message);
        }

        [Fact]
        public void Configure_DoesNotRequireTheOtherProviderConnection()
        {
            Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", ProviderFor(true, CreateConfiguration(withSqlServer: false)));
            Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", ProviderFor(false, CreateConfiguration(withSqlite: false)));
        }
    }
}
