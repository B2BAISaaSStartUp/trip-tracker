using Microsoft.EntityFrameworkCore;
using TripTracker.SharedKernel.TripTracker.Core;

namespace TripTracker.Markers.Persistence;

/// <summary>Applies the pending migrations of the "markers" schema at start-up (see <see cref="DatabaseOptions"/>).</summary>
internal sealed class MarkersDatabaseMigrator : IDatabaseMigrator
{
    private readonly MarkersDbContext _db;

    public MarkersDatabaseMigrator(MarkersDbContext db)
    {
        _db = db;
    }

    public string Name => MarkersDbContext.SchemaName;

    public Task MigrateAsync(CancellationToken cancellationToken) => _db.Database.MigrateAsync(cancellationToken);
}
