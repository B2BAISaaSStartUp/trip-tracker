using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TripTracker.Tracking.Persistence;

/// <summary>
/// Used only by <c>dotnet ef</c>. Reads the connection string from the <c>ConnectionStrings__Tracking</c>
/// environment variable, so no credentials live in the repository.
/// </summary>
internal sealed class TrackingDbContextFactory : IDesignTimeDbContextFactory<TrackingDbContext>
{
    public TrackingDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Tracking");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set the ConnectionStrings__Tracking environment variable before running dotnet ef.");
        }

        var options = new DbContextOptionsBuilder<TrackingDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(
                TrackingModule.MigrationsHistoryTable,
                TrackingDbContext.SchemaName))
            .Options;

        return new TrackingDbContext(options);
    }
}
