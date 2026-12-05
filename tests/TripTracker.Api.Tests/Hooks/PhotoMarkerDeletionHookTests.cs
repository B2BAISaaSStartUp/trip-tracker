using CSharpFunctionalExtensions;
using TripTracker.Api.Hooks;
using TripTracker.Api.Tests.Support;
using TripTracker.Photos.Contracts;
using TripTracker.SharedKernel.TripTracker.Photos;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Api.Tests.Hooks;

/// <summary>
/// Before a marker is deleted its photos are detached, one by one. The first failure ends the work and is returned;
/// no exception is caught.
/// </summary>
public class PhotoMarkerDeletionHookTests
{
    private const string List = "List";
    private const string Assign = "AssignMarker";

    private static readonly Guid TripId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid MarkerId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid First = Guid.Parse("eeeeeeee-eeee-eeee-eeee-000000000001");
    private static readonly Guid Second = Guid.Parse("eeeeeeee-eeee-eeee-eeee-000000000002");
    private static readonly Guid Third = Guid.Parse("eeeeeeee-eeee-eeee-eeee-000000000003");

    private readonly CallLog _log = new();
    private readonly FakePhotos _photos;
    private readonly CancellationTokenSource _cancellation = new();

    public PhotoMarkerDeletionHookTests()
    {
        _photos = new FakePhotos(_log) { OnTheMarker = [First, Second, Third] };
    }

    private Task<UnitResult<Error>> RunAsync() =>
        new PhotoMarkerDeletionHook(_photos).OnMarkerDeletingAsync(TripId, MarkerId, _cancellation.Token);

    private static ServiceCall Listing => new(List, TripId, Argument: MarkerId);

    // Detaching is assigning no marker.
    private static ServiceCall Detaching(Guid photoId) => new(Assign, TripId, photoId);

    [Fact]
    public async Task OnMarkerDeleting_DetachesEveryPhotoOfTheMarker()
    {
        var result = await RunAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(new object[] { Listing, Detaching(First), Detaching(Second), Detaching(Third) }, _log.Calls);
        Assert.All(_log.Tokens, token => Assert.Equal(_cancellation.Token, token));
    }

    [Fact]
    public async Task OnMarkerDeleting_WhenTheMarkerHasNoPhotos_ChangesNothing()
    {
        _photos.OnTheMarker = [];

        var result = await RunAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(new object[] { Listing }, _log.Calls);
    }

    [Fact]
    public async Task OnMarkerDeleting_WhenThePhotosCannotBeListed_ReturnsThatErrorAndDetachesNothing()
    {
        var error = Error.Failure("photo.list.failed", "The photos could not be read");
        _photos.ListFailure = error;

        var result = await RunAsync();

        Assert.Same(error, result.Error);
        Assert.Equal(new object[] { Listing }, _log.Calls);
    }

    // Photos detached before the failure stay detached. The marker is not deleted, so deleting it again finishes.
    [Fact]
    public async Task OnMarkerDeleting_WhenAPhotoCannotBeDetached_StopsThereAndReturnsThatError()
    {
        var error = Error.NotFound("photo.not.found", "Photo was not found");
        _photos.FailingPhoto = Second;
        _photos.AssignFailure = error;

        var result = await RunAsync();

        Assert.Same(error, result.Error);
        Assert.Equal(new object[] { Listing, Detaching(First), Detaching(Second) }, _log.Calls);
    }

    [Fact]
    public async Task OnMarkerDeleting_WhenListingThrows_LetsTheExceptionThrough()
    {
        var exception = new InvalidOperationException("The database is gone");
        _photos.ListException = exception;

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(RunAsync);

        Assert.Same(exception, thrown);
        Assert.Equal(new object[] { Listing }, _log.Calls);
    }

    [Fact]
    public async Task OnMarkerDeleting_WhenDetachingThrows_LetsTheExceptionThroughAndStops()
    {
        var exception = new InvalidOperationException("The database is gone");
        _photos.FailingPhoto = Second;
        _photos.AssignException = exception;

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(RunAsync);

        Assert.Same(exception, thrown);
        Assert.Equal(new object[] { Listing, Detaching(First), Detaching(Second) }, _log.Calls);
    }

    /// <summary>Only what the hook uses: the list and the assignment.</summary>
    private sealed class FakePhotos : IPhotoService
    {
        private readonly CallLog _log;

        public FakePhotos(CallLog log)
        {
            _log = log;
        }

        public IReadOnlyList<Guid> OnTheMarker { get; set; } = [];

        public Error? ListFailure { get; set; }

        public Exception? ListException { get; set; }

        /// <summary>The photo whose assignment fails or throws.</summary>
        public Guid? FailingPhoto { get; set; }

        public Error? AssignFailure { get; set; }

        public Exception? AssignException { get; set; }

        public Task<Result<IReadOnlyList<PhotoDto>, Error>> ListAsync(
            Guid tripId,
            Guid? markerId,
            CancellationToken ct)
        {
            _log.Add(new ServiceCall(List, tripId, Argument: markerId), ct);
            if (ListException is not null)
            {
                throw ListException;
            }

            IReadOnlyList<PhotoDto> photos = OnTheMarker.Select(Photo).ToList();
            return Task.FromResult(ListFailure is { } error
                ? Result.Failure<IReadOnlyList<PhotoDto>, Error>(error)
                : Result.Success<IReadOnlyList<PhotoDto>, Error>(photos));
        }

        public Task<Result<PhotoDto, Error>> AssignMarkerAsync(
            Guid tripId,
            Guid photoId,
            Guid? markerId,
            CancellationToken ct)
        {
            _log.Add(new ServiceCall(Assign, tripId, photoId, markerId), ct);
            if (photoId == FailingPhoto)
            {
                if (AssignException is not null)
                {
                    throw AssignException;
                }

                return Task.FromResult(Result.Failure<PhotoDto, Error>(AssignFailure!));
            }

            return Task.FromResult(Result.Success<PhotoDto, Error>(Photo(photoId)));
        }

        public Task<Result<PhotoDto, Error>> UploadAsync(
            Guid tripId,
            PhotoUploadRequest request,
            CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<PhotoContent, Error>> OpenAsync(
            Guid tripId,
            Guid photoId,
            PhotoVariant variant,
            CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<UnitResult<Error>> DeleteAsync(Guid tripId, Guid photoId, CancellationToken ct) =>
            throw new NotSupportedException();

        private static PhotoDto Photo(Guid id) => new(
            id,
            TripId,
            MarkerId,
            "rynok.jpg",
            "image/jpeg",
            7,
            1,
            1,
            null,
            null,
            null,
            true,
            DateTimeOffset.UnixEpoch);
    }
}
