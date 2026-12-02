namespace TripTracker.SharedKernel.TripTracker.Core;

/// <summary>Settings of the <c>Database</c> configuration section, shared by every module that has data.</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>
    /// When <c>true</c>, the API applies the pending EF Core migrations of every module at start-up, before any
    /// other hosted service (such as the first-administrator seeder) runs. Off by default: then the database is
    /// not touched. Compose turns it on.
    /// </summary>
    public bool MigrateOnStartup { get; set; }
}
