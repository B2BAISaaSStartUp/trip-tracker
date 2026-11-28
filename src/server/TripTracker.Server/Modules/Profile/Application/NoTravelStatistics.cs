using CSharpFunctionalExtensions;
using TripTracker.Profile.Contracts;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Application;

/// <summary>
/// Used while the host provides no <see cref="ITravelStatisticsSource"/>: distance and countries are unknown,
/// because they are not available until Tracking provides route statistics.
/// </summary>
internal sealed class NoTravelStatistics : ITravelStatisticsSource
{
    public Task<Result<TravelStatistics, Error>> GetOwnAsync(CancellationToken ct) =>
        Task.FromResult(Result.Success<TravelStatistics, Error>(new TravelStatistics(null, null)));
}
