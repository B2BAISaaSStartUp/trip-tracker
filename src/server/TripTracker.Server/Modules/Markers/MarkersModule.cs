using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TripTracker.Markers.Application;
using TripTracker.Markers.Contracts;
using TripTracker.Markers.Persistence;
using TripTracker.SharedKernel.TripTracker.Core;

namespace TripTracker.Markers;

/// <summary>Registers the Markers module.</summary>
public static class MarkersModule
{
    /// <summary>Name of the connection string used by the Markers module.</summary>
    public const string ConnectionStringName = "Markers";

    internal const string MigrationsHistoryTable = "__ef_migrations_history";

    /// <summary>
    /// Registers Markers services. Reads <c>ConnectionStrings:Markers</c> from configuration
    /// (user secrets or environment variables in development; never commit it). The host must also register
    /// <c>ICurrentUser</c>, and may register <see cref="IMarkerDeletionHook"/> implementations.
    /// </summary>
    /// <exception cref="InvalidOperationException">The connection string is not configured.</exception>
    public static IServiceCollection AddMarkersModule(this IServiceCollection services, IConfiguration configuration)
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
                npgsql => npgsql.MigrationsHistoryTable(MigrationsHistoryTable, MarkersDbContext.SchemaName)));

        services.AddScoped<IDatabaseMigrator, MarkersDatabaseMigrator>();

        return services;
    }

    /// <summary>Wires everything except the database provider, which tests replace with an in-memory one.</summary>
    internal static void Register(IServiceCollection services, Action<DbContextOptionsBuilder> configureDatabase)
    {
        services.AddDbContext<MarkersDbContext>(configureDatabase);
        services.AddScoped<IMarkerRepository, MarkerRepository>();

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<MarkerService>();
        services.AddScoped<IMarkerService>(provider => provider.GetRequiredService<MarkerService>());
        services.AddScoped<IMarkerTripCleanup>(provider => provider.GetRequiredService<MarkerService>());
    }
}
