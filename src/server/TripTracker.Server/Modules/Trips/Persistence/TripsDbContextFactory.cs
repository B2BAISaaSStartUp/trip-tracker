using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TripTracker.Trips.Persistence;

/// <summary>
/// Used only by <c>dotnet ef</c>. Reads the connection string from the <c>ConnectionStrings__Trips</c>
/// environment variable, so no credentials live in the repository.
/// </summary>
internal sealed class TripsDbContextFactory : IDesignTimeDbContextFactory<TripsDbContext>
{
    public TripsDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Trips");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set the ConnectionStrings__Trips environment variable before running dotnet ef.");
        }

        var options = new DbContextOptionsBuilder<TripsDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(
                TripsModule.MigrationsHistoryTable,
                TripsDbContext.SchemaName))
            .Options;

        return new TripsDbContext(options);
    }
}
