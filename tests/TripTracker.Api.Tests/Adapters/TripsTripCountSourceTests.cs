using CSharpFunctionalExtensions;
using TripTracker.Api.Adapters;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Trips.Contracts;

namespace TripTracker.Api.Tests.Adapters;

public class TripsTripCountSourceTests
{
    private readonly FakeTrips _trips = new();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(250)]
    public async Task Count_IsTheTotalOfTheTripList_AskingForTheSmallestPage(long total)
    {
        _trips.Answer = new PagedList<TripDto> { TotalCount = total, Page = 1, PageSize = 1 };

        var result = await new TripsTripCountSource(_trips).CountOwnTripsAsync(CancellationToken.None);

        Assert.Equal(total, result.Value);
        var query = Assert.Single(_trips.Queries);
        Assert.Equal(new ListTripsQuery { PageSize = 1 }, query);
    }

    [Fact]
    public async Task Count_PassesTheErrorOn()
    {
        var error = Error.Unauthorized("trip.user.not.authenticated", "You must be signed in to do this");
        _trips.Answer = error;

        var result = await new TripsTripCountSource(_trips).CountOwnTripsAsync(CancellationToken.None);

        Assert.Equal(error, result.Error);
    }

    /// <summary>Only the list is available.</summary>
    private sealed class FakeTrips : ITripService
    {
        public Result<PagedList<TripDto>, Error> Answer { get; set; }

        public List<ListTripsQuery> Queries { get; } = [];

        public Task<Result<PagedList<TripDto>, Error>> ListAsync(ListTripsQuery query, CancellationToken ct)
        {
            Queries.Add(query);
            return Task.FromResult(Answer);
        }

        public Task<Result<TripDto, Error>> CreateAsync(CreateTripRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<TripDto, Error>> GetAsync(Guid tripId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<TripDto, Error>> UpdateAsync(Guid tripId, UpdateTripRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<UnitResult<Error>> DeleteAsync(Guid tripId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<TripDto, Error>> ChangeAccessLevelAsync(
            Guid tripId,
            TripAccessLevel level,
            CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<SharedTripDto, Error>> GetByShareTokenAsync(string shareToken, CancellationToken ct) =>
            throw new NotSupportedException();
    }
}
