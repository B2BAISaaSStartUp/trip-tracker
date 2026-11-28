using TripTracker.Profile.Contracts;
using TripTracker.Profile.Tests.Fakes;
using TripTracker.SharedKernel.TripTracker.Profile;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Tests.Application;

public class ProfileStatisticsTests
{
    [Fact]
    public async Task Statistics_CountTheUsersTrips_AndLeaveTheRestUnknown()
    {
        var bed = new ProfileTestBed();
        bed.Trips.Counts[bed.Ann] = 3;
        bed.Trips.Counts[bed.Bob] = 7;

        var result = await bed.GetStatisticsAsync();

        Assert.Equal(new ProfileStatisticsDto(3, CountriesVisited: null, DistanceKm: null), result.Value);
    }

    [Fact]
    public async Task Statistics_PassOnWhatTheTravelSourceKnows()
    {
        var travel = new FakeTravelStatisticsSource { Answer = new TravelStatistics(4, 1234.5) };
        var bed = new ProfileTestBed(travel);

        var result = await bed.GetStatisticsAsync();

        Assert.Equal(new ProfileStatisticsDto(0, 4, 1234.5), result.Value);
    }

    [Fact]
    public async Task Statistics_WhenCountingTripsFails_Fail()
    {
        var bed = new ProfileTestBed();
        var failure = Error.Failure("trips.unavailable", "Trips cannot be counted");
        bed.Trips.Failure = failure;

        var result = await bed.GetStatisticsAsync();

        Assert.Equal(failure, result.Error);
    }

    [Fact]
    public async Task Statistics_WhenTheTravelSourceFails_Fail()
    {
        var failure = Error.Failure("travel.unavailable", "Travel statistics are not available");
        var bed = new ProfileTestBed(new FakeTravelStatisticsSource { Answer = failure });

        var result = await bed.GetStatisticsAsync();

        Assert.Equal(failure, result.Error);
    }
}
