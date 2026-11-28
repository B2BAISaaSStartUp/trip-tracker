using CSharpFunctionalExtensions;
using TripTracker.Profile.Contracts;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Tests.Fakes;

internal sealed class FakeTravelStatisticsSource : ITravelStatisticsSource
{
    public Result<TravelStatistics, Error> Answer { get; set; } = new TravelStatistics(null, null);

    public Task<Result<TravelStatistics, Error>> GetOwnAsync(CancellationToken ct) => Task.FromResult(Answer);
}
