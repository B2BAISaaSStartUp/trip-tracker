using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Contracts;

/// <summary>
/// EXTENSION POINT (FR-05): distance and visited countries of the signed-in user. They come from route data, and
/// are not available until Tracking provides route statistics. Unless the host registers an implementation, the
/// module reports both as unknown.
/// </summary>
public interface ITravelStatisticsSource
{
    /// <summary>Gets what is known about the signed-in user's travel.</summary>
    Task<Result<TravelStatistics, Error>> GetOwnAsync(CancellationToken ct);
}
