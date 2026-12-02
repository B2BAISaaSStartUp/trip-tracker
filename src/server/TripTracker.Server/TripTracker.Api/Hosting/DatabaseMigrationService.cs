using Microsoft.Extensions.Options;
using TripTracker.SharedKernel.TripTracker.Core;

namespace TripTracker.Api.Hosting;

/// <summary>
/// Applies the migrations of all modules at start-up when <c>Database:MigrateOnStartup</c> is on. A failure stops
/// the host: running with a half-created schema would only move the error to the first request.
/// </summary>
public sealed class DatabaseMigrationService : IHostedService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly DatabaseOptions _options;
    private readonly ILogger<DatabaseMigrationService> _logger;

    public DatabaseMigrationService(
        IServiceScopeFactory scopes,
        IOptions<DatabaseOptions> options,
        ILogger<DatabaseMigrationService> logger)
    {
        _scopes = scopes;
        _options = options.Value;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_options.MigrateOnStartup)
        {
            _logger.LogInformation("Database migrations are not applied at start-up (Database:MigrateOnStartup is off).");
            return;
        }

        using var scope = _scopes.CreateScope();
        foreach (var migrator in scope.ServiceProvider.GetServices<IDatabaseMigrator>())
        {
            try
            {
                _logger.LogInformation("Applying the migrations of the {Module} module.", migrator.Name);
                await migrator.MigrateAsync(cancellationToken);
            }
            catch (Exception exception)
            {
                _logger.LogCritical(exception, "The migrations of the {Module} module failed.", migrator.Name);
                throw;
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
