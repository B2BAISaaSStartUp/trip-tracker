using Microsoft.EntityFrameworkCore;
using TripTracker.SharedKernel.TripTracker.Core;

namespace TripTracker.Photos.Persistence;

/// <summary>Applies the pending migrations of the "photos" schema at start-up (see <see cref="DatabaseOptions"/>).</summary>
internal sealed class PhotosDatabaseMigrator : IDatabaseMigrator
{
    private readonly PhotosDbContext _db;

    public PhotosDatabaseMigrator(PhotosDbContext db)
    {
        _db = db;
    }

    public string Name => PhotosDbContext.SchemaName;

    public Task MigrateAsync(CancellationToken cancellationToken) => _db.Database.MigrateAsync(cancellationToken);
}
