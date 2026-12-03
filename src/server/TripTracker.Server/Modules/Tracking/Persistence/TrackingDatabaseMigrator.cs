using Microsoft.EntityFrameworkCore;
using TripTracker.SharedKernel.TripTracker.Core;

namespace TripTracker.Tracking.Persistence;

/// <summary>Applies the pending migrations of the "tracking" schema at start-up (see <see cref="DatabaseOptions"/>).</summary>
internal sealed class TrackingDatabaseMigrator : IDatabaseMigrator
{
    private readonly TrackingDbContext _db;

    public TrackingDatabaseMigrator(TrackingDbContext db)
    {
        _db = db;
    }

    public string Name => TrackingDbContext.SchemaName;

    public Task MigrateAsync(CancellationToken cancellationToken) => _db.Database.MigrateAsync(cancellationToken);
}
