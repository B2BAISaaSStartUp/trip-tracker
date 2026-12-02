using Microsoft.EntityFrameworkCore;
using TripTracker.SharedKernel.TripTracker.Core;

namespace TripTracker.Profile.Persistence;

/// <summary>Applies the pending migrations of the "profile" schema at start-up (see <see cref="DatabaseOptions"/>).</summary>
internal sealed class ProfileDatabaseMigrator : IDatabaseMigrator
{
    private readonly ProfileDbContext _db;

    public ProfileDatabaseMigrator(ProfileDbContext db)
    {
        _db = db;
    }

    public string Name => ProfileDbContext.SchemaName;

    public Task MigrateAsync(CancellationToken cancellationToken) => _db.Database.MigrateAsync(cancellationToken);
}
