using Microsoft.EntityFrameworkCore;
using TripTracker.SharedKernel.TripTracker.Core;

namespace TripTracker.Identity.Persistence;

/// <summary>Applies the pending migrations of the "identity" schema at start-up (see <see cref="DatabaseOptions"/>).</summary>
internal sealed class IdentityDatabaseMigrator : IDatabaseMigrator
{
    private readonly IdentityStoreDbContext _db;

    public IdentityDatabaseMigrator(IdentityStoreDbContext db)
    {
        _db = db;
    }

    public string Name => IdentityStoreDbContext.SchemaName;

    public Task MigrateAsync(CancellationToken cancellationToken) => _db.Database.MigrateAsync(cancellationToken);
}
