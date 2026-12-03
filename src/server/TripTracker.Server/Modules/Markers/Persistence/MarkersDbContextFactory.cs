using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TripTracker.Markers.Persistence;

/// <summary>
/// Used only by <c>dotnet ef</c>. Reads the connection string from the <c>ConnectionStrings__Markers</c>
/// environment variable, so no credentials live in the repository.
/// </summary>
internal sealed class MarkersDbContextFactory : IDesignTimeDbContextFactory<MarkersDbContext>
{
    public MarkersDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Markers");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set the ConnectionStrings__Markers environment variable before running dotnet ef.");
        }

        var options = new DbContextOptionsBuilder<MarkersDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(
                MarkersModule.MigrationsHistoryTable,
                MarkersDbContext.SchemaName))
            .Options;

        return new MarkersDbContext(options);
    }
}
