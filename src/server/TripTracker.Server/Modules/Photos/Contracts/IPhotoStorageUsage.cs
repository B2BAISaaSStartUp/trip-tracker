namespace TripTracker.Photos.Contracts;

/// <summary>
/// Tells how much storage photos take, for the system statistics (FR-21). It only reads, and it does no access
/// check: the caller is responsible for checking the Admin role.
/// </summary>
public interface IPhotoStorageUsage
{
    /// <summary>
    /// Adds up the recorded sizes of the original files of all photos of all users, in bytes; 0 when there are
    /// none. It reads the photo records, not the file storage: thumbnails and files that no record points to are
    /// not counted.
    /// </summary>
    Task<long> GetTotalOriginalBytesAsync(CancellationToken ct);
}
