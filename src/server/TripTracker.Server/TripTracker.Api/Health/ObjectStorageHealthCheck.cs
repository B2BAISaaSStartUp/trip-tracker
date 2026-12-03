using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace TripTracker.Api.Health;

/// <summary>
/// Asks the MinIO liveness endpoint whether the photo storage is up. It needs no credentials. Like the database
/// check, it never puts an exception text into the answer.
/// </summary>
public sealed class ObjectStorageHealthCheck : IHealthCheck
{
    /// <summary>MinIO's own liveness endpoint, relative to the S3 address.</summary>
    public const string LivenessPath = "minio/health/live";

    private readonly HttpClient _client;
    private readonly ILogger _logger;

    /// <param name="client">Its <c>BaseAddress</c> is the S3 endpoint; its <c>Timeout</c> bounds the check.</param>
    public ObjectStorageHealthCheck(HttpClient client, ILogger logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _client.GetAsync(LivenessPath, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return HealthCheckResult.Healthy();
            }

            _logger.LogWarning("The storage health check got HTTP {StatusCode}.", (int)response.StatusCode);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "The storage health check failed.");
        }

        return HealthCheckResult.Unhealthy("The photo storage is not reachable.");
    }
}
