using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.Trips.Application;
using TripTracker.Trips.Contracts;
using TripTracker.Trips.Persistence;

namespace TripTracker.Trips;

/// <summary>Registers the Trips module.</summary>
public static class TripsModule
{
    /// <summary>Name of the connection string used by the Trips module.</summary>
    public const string ConnectionStringName = "Trips";

    internal const string MigrationsHistoryTable = "__ef_migrations_history";

    /// <summary>
    /// Registers Trips services. Reads <c>ConnectionStrings:Trips</c> from configuration
    /// (user secrets or environment variables in development; never commit it).
    /// </summary>
    /// <exception cref="InvalidOperationException">The connection string is not configured.</exception>
    public static IServiceCollection AddTripsModule(this IServiceCollection services, IConfiguration configuration)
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
                npgsql => npgsql.MigrationsHistoryTable(MigrationsHistoryTable, TripsDbContext.SchemaName)));

        services.AddScoped<IDatabaseMigrator, TripsDatabaseMigrator>();

        return services;
    }

    /// <summary>Wires everything except the database provider, which tests replace with an in-memory one.</summary>
    internal static void Register(IServiceCollection services, Action<DbContextOptionsBuilder> configureDatabase)
    {
        services.AddDbContext<TripsDbContext>(configureDatabase);
        services.AddScoped<ITripRepository, TripRepository>();

        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ITripAccess, TripAccessService>();
        services.AddScoped<ITripService, TripService>();
        services.AddScoped<ITripModeration, TripModerationService>();
        services.AddScoped<ITripModerationListing, TripModerationListing>();
        services.AddScoped<ITripModerationQuery, TripModerationQueryService>();
    }
}
