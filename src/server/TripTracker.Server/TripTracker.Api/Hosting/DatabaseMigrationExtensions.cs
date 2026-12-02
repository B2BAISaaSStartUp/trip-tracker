using TripTracker.SharedKernel.TripTracker.Core;

namespace TripTracker.Api.Hosting;

public static class DatabaseMigrationExtensions
{
    /// <summary>
    /// Reads the <c>Database</c> section and registers the start-up migration. Call it <b>before</b> the module
    /// registrations: hosted services start in registration order, and the first-administrator seeder of Identity
    /// needs the tables to exist.
    /// </summary>
    public static IServiceCollection AddDatabaseMigration(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        services.AddHostedService<DatabaseMigrationService>();
        return services;
    }
}
