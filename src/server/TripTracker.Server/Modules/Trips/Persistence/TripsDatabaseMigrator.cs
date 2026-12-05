using Microsoft.EntityFrameworkCore;
using TripTracker.SharedKernel.TripTracker.Core;

namespace TripTracker.Trips.Persistence;

/// <summary>Applies the pending migrations of the "trips" schema at start-up (see <see cref="DatabaseOptions"/>).</summary>
internal sealed class TripsDatabaseMigrator : IDatabaseMigrator
{
    private readonly TripsDbContext _db;

    public TripsDatabaseMigrator(TripsDbContext db)
    {
        _db = db;
    }

    public string Name => TripsDbContext.SchemaName;

    public Task MigrateAsync(CancellationToken cancellationToken) => _db.Database.MigrateAsync(cancellationToken);
}
