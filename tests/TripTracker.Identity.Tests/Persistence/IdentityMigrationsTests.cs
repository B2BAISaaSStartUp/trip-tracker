using Microsoft.EntityFrameworkCore;
using TripTracker.Identity.Persistence;

namespace TripTracker.Identity.Tests.Persistence;

/// <summary>
/// The migrations must match the model (NFR-08 groundwork: the schema is created by migrations, not by hand). The
/// Npgsql provider builds the model without connecting, so these checks need no database.
/// </summary>
public class IdentityMigrationsTests
{
    // Never opened. Contains no real credentials.
    private const string OfflineConnectionString = "Host=localhost;Database=offline";

    private static IdentityStoreDbContext NewContext() =>
        new(new DbContextOptionsBuilder<IdentityStoreDbContext>().UseNpgsql(OfflineConnectionString).Options);

    [Fact]
    public void Migrations_Exist()
    {
        using var db = NewContext();

        Assert.NotEmpty(db.Database.GetMigrations());
    }

    [Fact]
    public void Model_HasNoChangesMissingFromTheMigrations()
    {
        using var db = NewContext();

        // When this fails, the model was changed without `dotnet ef migrations add` (see deploy/local/README.md).
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Migrator_IsNamedAfterTheSchema()
    {
        using var db = NewContext();

        Assert.Equal(IdentityStoreDbContext.SchemaName, new IdentityDatabaseMigrator(db).Name);
    }
}
