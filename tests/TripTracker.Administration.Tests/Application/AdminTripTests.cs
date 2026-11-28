using TripTracker.Administration.Tests.Fakes;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;

namespace TripTracker.Administration.Tests.Application;

public class AdminTripTests
{
    private readonly AdminTestBed _bed = new();

    public static TheoryData<Error> HideErrors() => new()
    {
        Error.NotFound("trip.not.found", "Trip was not found"),
        Error.Conflict("trip.moderation.not.public", "Only public trips can be hidden"),
    };

    [Theory]
    [InlineData(null)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ListTrips_PassesTheQueryOn_AndReturnsThePage(bool? hidden)
    {
        var trip = new ModerationTripDto(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Carpathians",
            null,
            new DateOnly(2026, 5, 1),
            new DateOnly(2026, 5, 9),
            TripAccessLevel.Public,
            hidden ?? false,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch);
        var page = new PagedList<ModerationTripDto> { Items = [trip], TotalCount = 7, Page = 2, PageSize = 5 };
        _bed.Trips.Page = page;
        var query = new ListModerationTripsQuery { Hidden = hidden, Page = 2, PageSize = 5 };

        var result = await _bed.Service.ListTripsAsync(query, CancellationToken.None);

        Assert.Same(page, result.Value);
        Assert.Same(query, Assert.Single(_bed.Trips.Queries));
    }

    [Fact]
    public async Task ListTrips_WithAnInvalidQuery_ReturnsTheModulesError()
    {
        var error = Error.Validation("value.too.large", "Page is too large", "Page");
        _bed.Trips.Page = error;

        var result = await _bed.Service.ListTripsAsync(
            new ListModerationTripsQuery { Page = ListModerationTripsQuery.MaxPage + 1 },
            CancellationToken.None);

        Assert.Equal(error, result.Error);
    }

    [Fact]
    public async Task HideTrip_HidesThatTripOnly()
    {
        var tripId = Guid.NewGuid();

        var result = await _bed.Service.HideTripAsync(tripId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(tripId, Assert.Single(_bed.Moderation.Hidden));
        Assert.Empty(_bed.Moderation.Restored);
    }

    [Theory]
    [MemberData(nameof(HideErrors))]
    public async Task HideTrip_WhenItFails_ReturnsTheSameError(Error error)
    {
        _bed.Moderation.Answer = error;

        var result = await _bed.Service.HideTripAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(error, result.Error);
    }

    [Fact]
    public async Task RestoreTrip_RestoresThatTripOnly()
    {
        var tripId = Guid.NewGuid();

        var result = await _bed.Service.RestoreTripAsync(tripId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(tripId, Assert.Single(_bed.Moderation.Restored));
        Assert.Empty(_bed.Moderation.Hidden);
    }

    [Fact]
    public async Task RestoreTrip_OfAnUnknownTrip_ReturnsTheSameError()
    {
        var error = Error.NotFound("trip.not.found", "Trip was not found");
        _bed.Moderation.Answer = error;

        var result = await _bed.Service.RestoreTripAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(error, result.Error);
    }
}
