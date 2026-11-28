namespace TripTracker.SharedKernel.TripTracker.Administration;

/// <summary>System totals shown to administrators (FR-21).</summary>
/// <param name="UserCount">All accounts, including administrators and blocked accounts.</param>
/// <param name="TripCount">All trips of all users, whatever their access level and whether or not they are hidden.</param>
/// <param name="StorageBytes">
/// Total size of the original files of all photos, in bytes. Thumbnails, avatars and files that no photo record
/// points to are not counted.
/// </param>
public sealed record SystemStatisticsDto(long UserCount, long TripCount, long StorageBytes);
