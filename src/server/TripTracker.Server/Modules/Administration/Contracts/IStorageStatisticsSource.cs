using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Administration.Contracts;

/// <summary>
/// Tells how much storage the photos of all users take. The host implements it, so Administration does not depend
/// on the module that stores photos.
/// </summary>
public interface IStorageStatisticsSource
{
    /// <summary>Total size of the original photo files, in bytes.</summary>
    Task<Result<long, Error>> GetStorageBytesAsync(CancellationToken ct);
}
