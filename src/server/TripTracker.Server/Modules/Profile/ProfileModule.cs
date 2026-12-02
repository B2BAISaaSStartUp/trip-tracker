using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TripTracker.Profile.Application;
using TripTracker.Profile.Contracts;
using TripTracker.Profile.Persistence;
using TripTracker.SharedKernel.TripTracker.Core;

namespace TripTracker.Profile;

/// <summary>Registers the Profile module: bio, avatar and travel statistics (FR-05).</summary>
public static class ProfileModule
{
    /// <summary>Name of the connection string used by the Profile module.</summary>
    public const string ConnectionStringName = "Profile";

    internal const string MigrationsHistoryTable = "__ef_migrations_history";

    /// <summary>
    /// Registers Profile services. Reads <c>ConnectionStrings:Profile</c> from configuration (user secrets or
    /// environment variables in development; never commit it). The host must also register <c>ICurrentUser</c>,
    /// <see cref="IProfileAccount"/> and <see cref="ITripCountSource"/>, and may register an
    /// <see cref="ITravelStatisticsSource"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The connection string is not configured.</exception>
    public static IServiceCollection AddProfileModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string 'ConnectionStrings:{ConnectionStringName}' is not configured.");
        }

        Register(
            services,
            db => db.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable(MigrationsHistoryTable, ProfileDbContext.SchemaName)));

        services.AddScoped<IDatabaseMigrator, ProfileDatabaseMigrator>();

        return services;
    }

    /// <summary>Wires everything except the database provider, which tests replace with an in-memory one.</summary>
    internal static void Register(IServiceCollection services, Action<DbContextOptionsBuilder> configureDatabase)
    {
        services.AddDbContext<ProfileDbContext>(configureDatabase);
        services.AddScoped<IProfileRepository, ProfileRepository>();

        services.TryAddSingleton(TimeProvider.System);

        // A default only: a host's own source wins, whether it is registered before or after the module.
        services.TryAddScoped<ITravelStatisticsSource, NoTravelStatistics>();
        services.AddScoped<IProfileService, ProfileService>();
    }
}
