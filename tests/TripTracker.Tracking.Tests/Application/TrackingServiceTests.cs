using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Tracking;
using TripTracker.Tracking.Tests.Fakes;

namespace TripTracker.Tracking.Tests.Application;

public class TrackingServiceTests
{
    private readonly TrackingTestBed _bed = new();

    private static void AssertCounts(TrackUploadResultDto result, int received, int stored, int duplicates, int rejected = 0)
    {
        Assert.Equal(received, result.Received);
        Assert.Equal(stored, result.Stored);
        Assert.Equal(duplicates, result.Duplicates);
        Assert.Equal(rejected, result.Rejected.Count);
    }

    [Fact]
    public async Task Upload_StoresEveryNewPoint()
    {
        var result = await _bed.UploadAsync(TrackingTestBed.Point(0), TrackingTestBed.Point(1), TrackingTestBed.Point(2));

        Assert.True(result.IsSuccess);
        AssertCounts(result.Value, received: 3, stored: 3, duplicates: 0);
        Assert.Equal(3, _bed.Repository.All.Count);
        Assert.All(_bed.Repository.All, p => Assert.Equal(TrackingTestBed.Owner, p.RecordedBy));
    }

    // NFR-08: the app resends its buffer when the answer to the first upload is lost.
    [Fact]
    public async Task Upload_ResentPoint_IsNotStoredTwice()
    {
        var point = TrackingTestBed.Point();

        var first = await _bed.UploadAsync(point);
        var second = await _bed.UploadAsync(point);

        AssertCounts(first.Value, received: 1, stored: 1, duplicates: 0);
        AssertCounts(second.Value, received: 1, stored: 0, duplicates: 1);
        Assert.Single(_bed.Repository.All);
    }

    [Fact]
    public async Task Upload_BatchOverlappingAStoredOne_StoresOnlyTheNewPoints()
    {
        var a = TrackingTestBed.Point(0);
        var b = TrackingTestBed.Point(1);
        var c = TrackingTestBed.Point(2);
        await _bed.UploadAsync(a, b);

        var result = await _bed.UploadAsync(b, c);

        AssertCounts(result.Value, received: 2, stored: 1, duplicates: 1);
        Assert.Equal(3, _bed.Repository.All.Count);
    }

    [Fact]
    public async Task Upload_SamePointTwiceInOneBatch_IsStoredOnce()
    {
        var point = TrackingTestBed.Point();

        var result = await _bed.UploadAsync(point, point);

        AssertCounts(result.Value, received: 2, stored: 1, duplicates: 1);
        Assert.Single(_bed.Repository.All);
    }

    [Fact]
    public async Task Upload_SameClientPointIdInAnotherTrip_IsStored()
    {
        var id = Guid.NewGuid();
        await _bed.UploadAsync(TrackingTestBed.Trip, TrackingTestBed.Point(clientPointId: id));

        var result = await _bed.UploadAsync(TrackingTestBed.OtherTrip, TrackingTestBed.Point(clientPointId: id));

        Assert.Equal(1, result.Value.Stored);
        Assert.Equal(2, _bed.Repository.All.Count);
    }

    // One bad point must not block the batch (and, in the app, every later point behind it).
    [Fact]
    public async Task Upload_WithOneInvalidPoint_StoresTheValidOnesAndNamesTheRejected()
    {
        var good = TrackingTestBed.Point(0);
        var bad = TrackingTestBed.Point(1, latitude: 91);
        var alsoGood = TrackingTestBed.Point(2);

        var result = await _bed.UploadAsync(good, bad, alsoGood);

        Assert.True(result.IsSuccess);
        AssertCounts(result.Value, received: 3, stored: 2, duplicates: 0, rejected: 1);
        var rejected = Assert.Single(result.Value.Rejected);
        Assert.Equal(1, rejected.Index);
        Assert.Equal(bad.ClientPointId, rejected.ClientPointId);
        Assert.Equal("tracking.point.latitude.invalid", rejected.Code);
        Assert.Equal(
            new[] { good.ClientPointId, alsoGood.ClientPointId },
            _bed.Repository.All.Select(p => p.ClientPointId));
    }

    [Fact]
    public async Task Upload_WithOnlyInvalidPoints_StoresNothingAndRejectsEach()
    {
        var result = await _bed.UploadAsync(
            TrackingTestBed.Point(0, latitude: 91),
            TrackingTestBed.Point(1, latitude: double.NaN));

        Assert.True(result.IsSuccess);
        AssertCounts(result.Value, received: 2, stored: 0, duplicates: 0, rejected: 2);
        Assert.Equal(new[] { 0, 1 }, result.Value.Rejected.Select(r => r.Index));
        Assert.Empty(_bed.Repository.All);
    }

    [Fact]
    public async Task Upload_WithAMissingPoint_RejectsItByIndex()
    {
        var result = await _bed.UploadAsync(TrackingTestBed.Point(0), null!);

        AssertCounts(result.Value, received: 2, stored: 1, duplicates: 0, rejected: 1);
        var rejected = Assert.Single(result.Value.Rejected);
        Assert.Equal(1, rejected.Index);
        Assert.Equal(Guid.Empty, rejected.ClientPointId);
        Assert.Equal("value.is.required", rejected.Code);
    }

    // Every point is counted once: as stored, as a duplicate or as rejected.
    [Fact]
    public async Task Upload_MixedBatch_CountsEachPointOnce()
    {
        var stored = TrackingTestBed.Point(0);
        await _bed.UploadAsync(stored);
        var fresh = TrackingTestBed.Point(1);
        var future = new TrackPointRequest(Guid.NewGuid(), 50.45, 30.52, null, null, DateTimeOffset.UtcNow.AddHours(1));

        var result = await _bed.UploadAsync(stored, fresh, future);

        AssertCounts(result.Value, received: 3, stored: 1, duplicates: 1, rejected: 1);
        Assert.Equal("tracking.point.time.in.future", result.Value.Rejected.Single().Code);
        Assert.Equal(2, _bed.Repository.All.Count);
    }

    [Fact]
    public async Task Upload_EmptyBatch_IsRejected()
    {
        var result = await _bed.UploadAsync();

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "tracking.batch.empty");
    }

    [Fact]
    public async Task Upload_TooLargeBatch_IsRejected()
    {
        var points = Enumerable.Range(0, UploadTrackPointsRequest.MaxPoints + 1)
            .Select(i => TrackingTestBed.Point(i))
            .ToArray();

        var result = await _bed.UploadAsync(points);

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "tracking.batch.too.large");
        Assert.Empty(_bed.Repository.All);
    }

    [Fact]
    public async Task Upload_WhenNotSignedIn_IsUnauthorized()
    {
        _bed.User.SignOut();

        var result = await _bed.UploadAsync(TrackingTestBed.Point());

        ErrorAssert.Fails(result, ErrorType.UNAUTHORIZED, "tracking.user.not.authenticated");
        Assert.Empty(_bed.Repository.All);
    }

    [Fact]
    public async Task GetRoute_ReturnsOnlyThisTripOldestFirst()
    {
        var late = TrackingTestBed.Point(10);
        var early = TrackingTestBed.Point(0);
        await _bed.UploadAsync(TrackingTestBed.Trip, late, early);
        await _bed.UploadAsync(TrackingTestBed.OtherTrip, TrackingTestBed.Point(5));

        var route = await _bed.Service.GetRouteAsync(TrackingTestBed.Trip, CancellationToken.None);

        Assert.True(route.IsSuccess);
        Assert.Equal(new[] { early.ClientPointId, late.ClientPointId }, route.Value.Select(p => p.ClientPointId));
    }

    [Fact]
    public async Task GetRoute_WorksForGuests()
    {
        await _bed.UploadAsync(TrackingTestBed.Point());
        _bed.User.SignOut();

        var route = await _bed.Service.GetRouteAsync(TrackingTestBed.Trip, CancellationToken.None);

        Assert.True(route.IsSuccess);
        Assert.Single(route.Value);
    }

    [Fact]
    public async Task Finish_WhenSignedIn_Succeeds()
    {
        var result = await _bed.Service.FinishRecordingAsync(TrackingTestBed.Trip, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Finish_WhenNotSignedIn_IsUnauthorized()
    {
        _bed.User.SignOut();

        var result = await _bed.Service.FinishRecordingAsync(TrackingTestBed.Trip, CancellationToken.None);

        ErrorAssert.Fails(result, ErrorType.UNAUTHORIZED, "tracking.user.not.authenticated");
    }

    [Fact]
    public async Task DeleteAllForTrip_RemovesOnlyThatTripsRoute()
    {
        await _bed.UploadAsync(TrackingTestBed.Trip, TrackingTestBed.Point(0), TrackingTestBed.Point(1));
        await _bed.UploadAsync(TrackingTestBed.OtherTrip, TrackingTestBed.Point(0));

        var result = await _bed.Service.DeleteAllForTripAsync(TrackingTestBed.Trip, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.All(_bed.Repository.All, p => Assert.Equal(TrackingTestBed.OtherTrip, p.TripId));
    }
}
