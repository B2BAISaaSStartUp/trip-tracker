using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Tracking;
using TripTracker.Tracking.Domain;
using TripTracker.Tracking.Tests.Fakes;

namespace TripTracker.Tracking.Tests.Application;

/// <summary>FR-11 and FR-12: finishing a recording, the simplified route and the route summary.</summary>
public class RouteFinishTests
{
    private const double MetersPerDegree = RouteGeometry.EarthRadiusMeters * Math.PI / 180;
    private const double Latitude = 50.45;

    private readonly TrackingTestBed _bed = new();

    /// <summary>A point <paramref name="east"/> and <paramref name="north"/> meters from a fixed start.</summary>
    private static TrackPointRequest At(double east, double north, int minute) =>
        new(
            Guid.NewGuid(),
            Latitude + (north / MetersPerDegree),
            30.52 + (east / (MetersPerDegree * Math.Cos(Latitude * Math.PI / 180))),
            null,
            5,
            TrackingTestBed.Start.AddMinutes(minute));

    private async Task<IReadOnlyList<TrackPointDto>> SimplifiedAsync() =>
        (await _bed.Service.GetSimplifiedRouteAsync(TrackingTestBed.Trip, CancellationToken.None)).Value;

    private Task<UnitResult<Error>> FinishAsync() =>
        _bed.Service.FinishRecordingAsync(TrackingTestBed.Trip, CancellationToken.None);

    [Fact]
    public async Task Finish_SimplifiesTheRoute_KeepingTheEndsAndTheCorner()
    {
        var route = new[] { At(0, 0, 0), At(250, 0, 1), At(500, 0, 2), At(500, 250, 3), At(500, 500, 4) };
        await _bed.UploadAsync(route);

        var finished = await FinishAsync();
        var simplified = await SimplifiedAsync();
        var full = await _bed.Service.GetRouteAsync(TrackingTestBed.Trip, CancellationToken.None);

        Assert.True(finished.IsSuccess);
        Assert.Equal(
            new[] { route[0].ClientPointId, route[2].ClientPointId, route[4].ClientPointId },
            simplified.Select(p => p.ClientPointId));
        Assert.Equal(5, full.Value.Count);
    }

    // The simplified route is a subset of the recorded points; the recorded points themselves are not changed.
    [Fact]
    public async Task Finish_KeepsASubsetOfTheOriginalPointsUnchanged()
    {
        var route = new[] { At(0, 0, 0), At(250, 20, 1), At(500, 0, 2), At(500, 250, 3), At(500, 500, 4) };
        await _bed.UploadAsync(route);
        var before = (await _bed.Service.GetRouteAsync(TrackingTestBed.Trip, CancellationToken.None)).Value;

        await FinishAsync();

        var after = (await _bed.Service.GetRouteAsync(TrackingTestBed.Trip, CancellationToken.None)).Value;
        var simplified = await SimplifiedAsync();
        Assert.Equal(before, after);
        Assert.All(simplified, p => Assert.Contains(p, after));
        Assert.True(simplified.Count < after.Count);
    }

    [Fact]
    public async Task Finish_Twice_GivesTheSameSimplifiedRoute()
    {
        await _bed.UploadAsync(At(0, 0, 0), At(250, 20, 1), At(500, 0, 2), At(500, 250, 3), At(500, 500, 4));

        await FinishAsync();
        var first = await SimplifiedAsync();
        await FinishAsync();
        var second = await SimplifiedAsync();

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task Finish_DropsGpsNoiseWithin50Meters()
    {
        await _bed.UploadAsync(At(0, 0, 0), At(250, 20, 1), At(500, -30, 2), At(750, 10, 3), At(1000, 0, 4));

        await FinishAsync();

        Assert.Equal(2, (await SimplifiedAsync()).Count);
    }

    [Fact]
    public async Task SimplifiedRoute_BeforeAnyFinish_IsTheFullRoute()
    {
        await _bed.UploadAsync(At(0, 0, 0), At(250, 0, 1), At(500, 0, 2));

        Assert.Equal(3, (await SimplifiedAsync()).Count);
    }

    [Fact]
    public async Task Finish_AgainAfterLatePoints_IncludesThem()
    {
        await _bed.UploadAsync(At(0, 0, 0), At(250, 0, 1), At(500, 0, 2));
        await FinishAsync();
        var late = At(500, 400, 3);
        await _bed.UploadAsync(late);

        var beforeSecondFinish = await SimplifiedAsync();
        await FinishAsync();
        var afterSecondFinish = await SimplifiedAsync();

        Assert.DoesNotContain(beforeSecondFinish, p => p.ClientPointId == late.ClientPointId);
        Assert.Equal(late.ClientPointId, afterSecondFinish[^1].ClientPointId);
        Assert.Equal(3, afterSecondFinish.Count);
    }

    [Fact]
    public async Task Finish_OnlyTouchesThisTrip()
    {
        await _bed.UploadAsync(TrackingTestBed.Trip, At(0, 0, 0), At(500, 0, 1));
        await _bed.UploadAsync(TrackingTestBed.OtherTrip, At(0, 0, 0), At(500, 0, 1));

        await FinishAsync();

        Assert.All(
            _bed.Repository.All.Where(p => p.TripId == TrackingTestBed.OtherTrip),
            p => Assert.False(p.IsInSimplifiedRoute));
    }

    [Fact]
    public async Task Finish_EmptyRoute_SucceedsWithoutSaving()
    {
        var result = await FinishAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(0, _bed.Repository.SaveCount);
    }

    [Fact]
    public async Task Summary_OfAnEmptyRoute_IsZero()
    {
        var summary = await _bed.Service.GetSummaryAsync(TrackingTestBed.Trip, CancellationToken.None);

        Assert.Equal(new TrackSummaryDto(0, 0, null, null, 0), summary.Value);
    }

    [Fact]
    public async Task Summary_GivesLengthPointCountAndTimes()
    {
        // Uploaded out of order: the summary follows the recording time.
        await _bed.UploadAsync(At(300, 400, 30), At(0, 0, 0), At(300, 0, 10));

        var summary = (await _bed.Service.GetSummaryAsync(TrackingTestBed.Trip, CancellationToken.None)).Value;

        Assert.Equal(0.7, summary.DistanceKm, precision: 3);
        Assert.Equal(3, summary.PointCount);
        Assert.Equal(TrackingTestBed.Start, summary.StartedAt);
        Assert.Equal(TrackingTestBed.Start.AddMinutes(30), summary.EndedAt);
    }

    // Stop, then Start again the next morning: the night is not time on the move.
    [Fact]
    public async Task Summary_MovingTime_LeavesOutThePauseBetweenTwoRecordings()
    {
        await _bed.UploadAsync(At(0, 0, 0), At(300, 0, 5), At(600, 0, 10));
        await _bed.UploadAsync(At(800, 0, 24 * 60), At(1100, 0, (24 * 60) + 5));

        var summary = (await _bed.Service.GetSummaryAsync(TrackingTestBed.Trip, CancellationToken.None)).Value;

        Assert.Equal(15L * 60, summary.MovingSeconds);
        Assert.Equal(TrackingTestBed.Start.AddMinutes((24 * 60) + 5), summary.EndedAt);
    }

    [Fact]
    public async Task Summary_CountsOnlyThisTrip()
    {
        await _bed.UploadAsync(TrackingTestBed.Trip, At(0, 0, 0), At(1000, 0, 1));
        await _bed.UploadAsync(TrackingTestBed.OtherTrip, At(0, 0, 0), At(0, 5000, 1));

        var summary = (await _bed.Service.GetSummaryAsync(TrackingTestBed.Trip, CancellationToken.None)).Value;

        Assert.Equal(2, summary.PointCount);
        Assert.Equal(1.0, summary.DistanceKm, precision: 3);
    }

    [Fact]
    public async Task Summary_WorksForGuests()
    {
        await _bed.UploadAsync(At(0, 0, 0), At(1000, 0, 1));
        _bed.User.SignOut();

        var summary = await _bed.Service.GetSummaryAsync(TrackingTestBed.Trip, CancellationToken.None);

        Assert.True(summary.IsSuccess);
        Assert.Equal(2, summary.Value.PointCount);
    }
}
