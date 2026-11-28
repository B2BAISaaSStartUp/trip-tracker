using TripTracker.Administration.Tests.Fakes;
using TripTracker.SharedKernel.TripTracker.Administration;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Administration.Tests.Application;

public class AdminStatisticsTests
{
    private readonly AdminTestBed _bed = new();

    [Fact]
    public async Task GetStatistics_ReturnsTheThreeTotals()
    {
        _bed.Users.Count = 12;
        _bed.Trips.Count = 34;
        _bed.Storage.Bytes = 5L * 1024 * 1024 * 1024;

        var result = await _bed.Service.GetStatisticsAsync(CancellationToken.None);

        Assert.Equal(new SystemStatisticsDto(12, 34, 5L * 1024 * 1024 * 1024), result.Value);
    }

    [Fact]
    public async Task GetStatistics_OfAnEmptySystem_ReturnsZeros()
    {
        var result = await _bed.Service.GetStatisticsAsync(CancellationToken.None);

        Assert.Equal(new SystemStatisticsDto(0, 0, 0), result.Value);
    }

    [Fact]
    public async Task GetStatistics_WhenTheStorageSourceFails_ReturnsItsError_AndCountsNothing()
    {
        var error = Error.Failure("storage.statistics.unavailable", "The storage total is not available");
        _bed.Storage.Bytes = error;

        var result = await _bed.Service.GetStatisticsAsync(CancellationToken.None);

        Assert.Equal(error, result.Error);
        Assert.Equal(0, _bed.Users.CountCalls);
        Assert.Equal(0, _bed.Trips.CountCalls);
    }
}
