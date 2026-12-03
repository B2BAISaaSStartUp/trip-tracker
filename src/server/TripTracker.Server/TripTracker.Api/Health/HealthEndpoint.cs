using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using TripTracker.Identity;
using TripTracker.Markers;
using TripTracker.Photos;
using TripTracker.Profile;
using TripTracker.Tracking;
using TripTracker.Trips;

namespace TripTracker.Api.Health;

/// <summary><c>GET /health</c>: 200 when PostgreSQL and the photo storage answer, 503 when one does not.</summary>
public static class HealthEndpoint
{
    public const string Path = "/health";

    public const string DatabaseCheckName = "database";
    public const string StorageCheckName = "storage";

    private const string StorageEndpointKey = "Photos:Storage:Endpoint";

    private static readonly TimeSpan StorageTimeout = TimeSpan.FromSeconds(3);

    private static readonly string[] ModuleConnectionNames =
    [
        IdentityModule.ConnectionStringName,
        TripsModule.ConnectionStringName,
        TrackingModule.ConnectionStringName,
        MarkersModule.ConnectionStringName,
        PhotosModule.ConnectionStringName,
        ProfileModule.ConnectionStringName,
    ];

    /// <summary>Registers the database and storage checks. Reads the module connection strings and <c>Photos:Storage:Endpoint</c>.</summary>
    /// <exception cref="InvalidOperationException">The storage endpoint is not an absolute http or https URL.</exception>
    public static IServiceCollection AddHealthEndpoint(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionStrings = ModuleConnectionNames
            .Select(configuration.GetConnectionString)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!)
            .ToArray();

        if (!Uri.TryCreate(configuration[StorageEndpointKey], UriKind.Absolute, out var endpoint)
            || (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException($"'{StorageEndpointKey}' must be an absolute http or https URL.");
        }

        // One client for the whole life of the application; the lifetime limit keeps DNS changes noticed.
        var client = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(2) })
        {
            BaseAddress = endpoint.AbsoluteUri.EndsWith('/') ? endpoint : new Uri(endpoint.AbsoluteUri + "/"),
            Timeout = StorageTimeout,
        };

        services.AddHealthChecks()
            .Add(new HealthCheckRegistration(
                DatabaseCheckName,
                provider => new DatabaseHealthCheck(
                    connectionStrings,
                    provider.GetRequiredService<ILoggerFactory>().CreateLogger<DatabaseHealthCheck>()),
                failureStatus: null,
                tags: null))
            .Add(new HealthCheckRegistration(
                StorageCheckName,
                provider => new ObjectStorageHealthCheck(
                    client,
                    provider.GetRequiredService<ILoggerFactory>().CreateLogger<ObjectStorageHealthCheck>()),
                failureStatus: null,
                tags: null));

        return services;
    }

    /// <summary>Maps <see cref="Path"/>. It is open to everyone: the answer holds only the names and states of the checks.</summary>
    public static IEndpointConventionBuilder MapHealthEndpoint(this IEndpointRouteBuilder endpoints) =>
        endpoints
            .MapHealthChecks(Path, new HealthCheckOptions
            {
                // The defaults already map Unhealthy to 503 and Healthy and Degraded to 200.
                AllowCachingResponses = false,
                ResponseWriter = WriteAsync,
            })
            .AllowAnonymous();

    private static Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json; charset=utf-8";

        var body = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.ToDictionary(entry => entry.Key, entry => entry.Value.Status.ToString()),
        };

        return JsonSerializer.SerializeAsync(context.Response.Body, body, cancellationToken: context.RequestAborted);
    }
}
