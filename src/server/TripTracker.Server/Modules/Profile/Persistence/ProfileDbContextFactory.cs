using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TripTracker.Profile.Persistence;

/// <summary>
/// Used only by <c>dotnet ef</c>. Reads the connection string from the <c>ConnectionStrings__Profile</c>
/// environment variable, so no credentials live in the repository.
/// </summary>
internal sealed class ProfileDbContextFactory : IDesignTimeDbContextFactory<ProfileDbContext>
{
    public ProfileDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Profile");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set the ConnectionStrings__Profile environment variable before running dotnet ef.");
        }

        var options = new DbContextOptionsBuilder<ProfileDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(
                ProfileModule.MigrationsHistoryTable,
                ProfileDbContext.SchemaName))
            .Options;

        return new ProfileDbContext(options);
    }
}
