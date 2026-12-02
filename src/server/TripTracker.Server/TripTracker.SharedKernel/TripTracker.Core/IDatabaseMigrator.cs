namespace TripTracker.SharedKernel.TripTracker.Core;

/// <summary>
/// Applies the pending EF Core migrations of one module. Each module with data registers one (scoped); the host
/// runs all of them at start-up when <see cref="DatabaseOptions.MigrateOnStartup"/> is on. The interface lives here
/// so that the host does not need to know the modules' internal database contexts.
/// </summary>
public interface IDatabaseMigrator
{
    /// <summary>Name of the module, used in the log.</summary>
    string Name { get; }

    Task MigrateAsync(CancellationToken cancellationToken);
}
