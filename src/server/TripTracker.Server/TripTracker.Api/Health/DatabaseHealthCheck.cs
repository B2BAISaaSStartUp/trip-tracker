using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace TripTracker.Api.Health;

/// <summary>
/// Opens a connection with every distinct module connection string and runs <c>SELECT 1</c>. The answer names no
/// server and carries no exception text: the details go to the log only.
/// </summary>
public sealed class DatabaseHealthCheck : IHealthCheck
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    private readonly string[] _connectionStrings;
    private readonly ILogger _logger;
    private readonly Func<string, CancellationToken, Task> _probe;

    /// <param name="connectionStrings">The connection strings of the modules; duplicates are probed once.</param>
    /// <param name="logger">Receives the reason when a probe fails.</param>
    /// <param name="probe">Replaces the real connection in tests.</param>
    public DatabaseHealthCheck(
        IEnumerable<string> connectionStrings,
        ILogger logger,
        Func<string, CancellationToken, Task>? probe = null)
    {
        _connectionStrings = connectionStrings.Distinct(StringComparer.Ordinal).ToArray();
        _logger = logger;
        _probe = probe ?? ProbeWithNpgsql;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (_connectionStrings.Length == 0)
        {
            return HealthCheckResult.Unhealthy("No database connection string is configured.");
        }

        foreach (var connectionString in _connectionStrings)
        {
            try
            {
                await _probe(connectionString, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(exception, "The database health check failed.");
                return HealthCheckResult.Unhealthy("The database is not reachable.");
            }
        }

        return HealthCheckResult.Healthy();
    }

    private static async Task ProbeWithNpgsql(string connectionString, CancellationToken cancellationToken)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString)
        {
            Timeout = (int)Timeout.TotalSeconds,
            CommandTimeout = (int)Timeout.TotalSeconds,
        };

        await using var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT 1", connection);
        await command.ExecuteScalarAsync(cancellationToken);
    }
}
