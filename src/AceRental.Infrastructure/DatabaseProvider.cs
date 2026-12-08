using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace AceRental.Infrastructure.Persistence;

/// <summary>
/// Choix du fournisseur de base de données : SQLite en développement, SQL Server sinon.
/// </summary>
public static class DatabaseProvider
{
    public const string SqliteConnectionName = "SqliteConnection";
    public const string SqlServerConnectionName = "DefaultConnection";

    public static bool IsDevelopment(string? environmentName) =>
        string.Equals(environmentName, "Development", StringComparison.OrdinalIgnoreCase);

    public static DbContextOptionsBuilder Configure(
        DbContextOptionsBuilder options,
        IConfiguration configuration,
        bool isDevelopment)
    {
        return isDevelopment
            ? options.UseSqlite(GetConnectionString(configuration, SqliteConnectionName))
            : options.UseSqlServer(GetConnectionString(configuration, SqlServerConnectionName));
    }

    private static string GetConnectionString(IConfiguration configuration, string name) =>
        configuration.GetConnectionString(name)
        ?? throw new InvalidOperationException($"La chaîne de connexion '{name}' est introuvable dans la configuration.");
}
