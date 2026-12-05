using CSharpFunctionalExtensions;
using TripTracker.Api.Hooks;
using TripTracker.Api.Tests.Support;
using TripTracker.Markers.Contracts;
using TripTracker.Photos.Contracts;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.Tracking.Contracts;
using TripTracker.Trips.Contracts;

namespace TripTracker.Api.Tests.Hooks;

/// <summary>
/// The hooks that remove a trip's markers, photos and route (FR-07). Each only hands the call to the cleanup of its
/// module: it changes no result and catches no exception.
/// </summary>
public class TripDeletionHookTests
{
    private const string Markers = "Markers";
    private const string Photos = "Photos";
    private const string Tracking = "Tracking";

    private static readonly Guid TripId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private readonly CallLog _log = new();
    private readonly FakeCleanup _cleanup;
    private readonly CancellationTokenSource _cancellation = new();

    public TripDeletionHookTests()
    {
        _cleanup = new FakeCleanup(_log);
    }

    private ITripDeletionHook Hook(string module) =>
        module switch
        {
            Markers => new MarkersTripDeletionHook(_cleanup),
            Photos => new PhotoTripDeletionHook(_cleanup),
            Tracking => new TrackingTripDeletionHook(_cleanup),
            _ => throw new ArgumentOutOfRangeException(nameof(module)),
        };

    [Theory]
    [InlineData(Markers)]
    [InlineData(Photos)]
    [InlineData(Tracking)]
    public async Task OnTripDeleting_AsksTheModuleToDeleteThatTripsData(string module)
    {
        var result = await Hook(module).OnTripDeletingAsync(TripId, _cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal(new object[] { new ServiceCall("DeleteAllForTrip", TripId) }, _log.Calls);
        Assert.Equal(_cancellation.Token, Assert.Single(_log.Tokens));
    }

    [Theory]
    [InlineData(Markers)]
    [InlineData(Photos)]
    [InlineData(Tracking)]
    public async Task OnTripDeleting_WhenTheModuleFails_ReturnsItsErrorUnchanged(string module)
    {
        var error = Error.Failure("photo.storage.unavailable", "The photo storage is not available; try again later");
        _cleanup.Answer = UnitResult.Failure(error);

        var result = await Hook(module).OnTripDeletingAsync(TripId, _cancellation.Token);

        Assert.True(result.IsFailure);
        Assert.Same(error, result.Error);
    }

    [Theory]
    [InlineData(Markers)]
    [InlineData(Photos)]
    [InlineData(Tracking)]
    public async Task OnTripDeleting_WhenTheModuleThrows_LetsTheExceptionThrough(string module)
    {
        var exception = new InvalidOperationException("The database is gone");
        _cleanup.Exception = exception;

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Hook(module).OnTripDeletingAsync(TripId, _cancellation.Token));

        Assert.Same(exception, thrown);
    }

    // The three cleanup contracts have the same shape, so one fake stands for whichever the hook takes.
    private sealed class FakeCleanup : IMarkerTripCleanup, IPhotoTripCleanup, ITrackingTripCleanup
    {
        private readonly CallLog _log;

        public FakeCleanup(CallLog log)
        {
            _log = log;
        }

        public UnitResult<Error> Answer { get; set; } = UnitResult.Success<Error>();

        public Exception? Exception { get; set; }

        public Task<UnitResult<Error>> DeleteAllForTripAsync(Guid tripId, CancellationToken ct)
        {
            _log.Add(new ServiceCall("DeleteAllForTrip", tripId), ct);
            return Exception is null ? Task.FromResult(Answer) : Task.FromException<UnitResult<Error>>(Exception);
        }
    }
}
