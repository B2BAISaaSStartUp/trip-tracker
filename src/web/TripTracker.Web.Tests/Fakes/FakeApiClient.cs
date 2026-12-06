using TripTracker.SharedKernel.TripTracker.Administration;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.Markers;
using TripTracker.SharedKernel.TripTracker.Photos;
using TripTracker.SharedKernel.TripTracker.Tracking;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Web.Models;
using TripTracker.Web.Services;

namespace TripTracker.Web.Tests.Fakes;

/// <summary>Returns prepared results; trip list and single trip results are used up in order.</summary>
internal sealed class FakeApiClient : IApiClient
{
    public ApiResult<AuthResponse> AuthResult { get; set; } = ApiResult<AuthResponse>.Success(ServerResponses.Auth());

    public Queue<ApiResult<PagedList<TripDto>>> TripResults { get; } = new();

    /// <summary>
    /// Answers to <see cref="GetTripAsync"/>, used up in order. A task that is not complete keeps the page waiting.
    /// </summary>
    public Queue<Task<ApiResult<TripDto>>> SingleTripAnswers { get; } = new();

    /// <summary>The cancellation tokens passed to <see cref="GetTripAsync"/>, in call order.</summary>
    public List<CancellationToken> SingleTripTokens { get; } = [];

    public ApiResult<IReadOnlyList<TrackPointDto>> RouteResult { get; set; } =
        ApiResult<IReadOnlyList<TrackPointDto>>.Success([]);

    /// <summary>When set, the route is answered by this task instead of <see cref="RouteResult"/>.</summary>
    public Task<ApiResult<IReadOnlyList<TrackPointDto>>>? RouteAnswer { get; set; }

    public ApiResult<TrackSummaryDto> SummaryResult { get; set; } =
        ApiResult<TrackSummaryDto>.Success(new TrackSummaryDto(0, 0, null, null, 0));

    public ApiResult<IReadOnlyList<MarkerDto>> MarkersResult { get; set; } =
        ApiResult<IReadOnlyList<MarkerDto>>.Success([]);

    public List<LoginRequest> Logins { get; } = [];

    public List<RegisterRequest> Registrations { get; } = [];

    public List<ListTripsQuery> TripQueries { get; } = [];

    /// <summary>Ids asked for with <see cref="GetTripAsync"/>, in call order.</summary>
    public List<Guid> SingleTripRequests { get; } = [];

    /// <summary>Ids whose route, summary or markers were asked for.</summary>
    public List<Guid> TripPartRequests { get; } = [];

    /// <summary>The cancellation tokens passed to those calls, in call order.</summary>
    public List<CancellationToken> TripPartTokens { get; } = [];

    /// <summary>
    /// Answers to <see cref="GetSharedTripAsync"/>, used up in order. A task that is not complete keeps the page
    /// waiting.
    /// </summary>
    public Queue<Task<ApiResult<SharedTripDto>>> SharedTripAnswers { get; } = new();

    /// <summary>Share tokens asked for with <see cref="GetSharedTripAsync"/>, in call order.</summary>
    public List<string> SharedTripRequests { get; } = [];

    /// <summary>The cancellation tokens passed to <see cref="GetSharedTripAsync"/>, in call order.</summary>
    public List<CancellationToken> SharedTripTokens { get; } = [];

    /// <summary>The trip id and share token of every guest call for a route, summary or markers.</summary>
    public List<(Guid TripId, string ShareToken)> SharedPartRequests { get; } = [];

    public Task<ApiResult<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        Registrations.Add(request);
        return Task.FromResult(AuthResult);
    }

    public Task<ApiResult<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        Logins.Add(request);
        return Task.FromResult(AuthResult);
    }

    public Task<ApiResult<PagedList<TripDto>>> GetTripsAsync(ListTripsQuery query, CancellationToken ct = default)
    {
        TripQueries.Add(query);
        return Task.FromResult(TripResults.Dequeue());
    }

    public Task<ApiResult<TripDto>> GetTripAsync(Guid tripId, CancellationToken ct = default)
    {
        SingleTripRequests.Add(tripId);
        SingleTripTokens.Add(ct);
        return SingleTripAnswers.Dequeue();
    }

    /// <summary>Prepares the next answer to <see cref="GetTripAsync"/>.</summary>
    public void AnswerTrip(ApiResult<TripDto> result) => SingleTripAnswers.Enqueue(Task.FromResult(result));

    public Task<ApiResult<IReadOnlyList<TrackPointDto>>> GetSimplifiedRouteAsync(
        Guid tripId,
        CancellationToken ct = default)
    {
        TripPartRequests.Add(tripId);
        TripPartTokens.Add(ct);
        return RouteAnswer ?? Task.FromResult(RouteResult);
    }

    public Task<ApiResult<TrackSummaryDto>> GetTrackSummaryAsync(Guid tripId, CancellationToken ct = default)
    {
        TripPartRequests.Add(tripId);
        TripPartTokens.Add(ct);
        return Task.FromResult(SummaryResult);
    }

    public Task<ApiResult<IReadOnlyList<MarkerDto>>> GetMarkersAsync(Guid tripId, CancellationToken ct = default)
    {
        TripPartRequests.Add(tripId);
        TripPartTokens.Add(ct);
        return Task.FromResult(MarkersResult);
    }

    /// <summary>The answer to <see cref="GetPhotosAsync"/>.</summary>
    public ApiResult<IReadOnlyList<PhotoDto>> PhotosResult { get; set; } =
        ApiResult<IReadOnlyList<PhotoDto>>.Success([]);

    /// <summary>When set, the photos are answered by this task instead of <see cref="PhotosResult"/>.</summary>
    public Task<ApiResult<IReadOnlyList<PhotoDto>>>? PhotosAnswer { get; set; }

    /// <summary>The trip ids the photos were asked for, in call order.</summary>
    public List<Guid> PhotoRequests { get; } = [];

    /// <summary>The cancellation tokens passed to <see cref="GetPhotosAsync"/>, in call order.</summary>
    public List<CancellationToken> PhotoTokens { get; } = [];

    /// <summary>The cancellation tokens passed to <see cref="GetThumbnailAsync"/>, in call order.</summary>
    public List<CancellationToken> ThumbnailTokens { get; } = [];

    /// <summary>
    /// Decides the answer to <see cref="GetThumbnailAsync"/> for a photo; by default every thumbnail arrives at once.
    /// A task that is not complete keeps the tile waiting.
    /// </summary>
    public Func<Guid, Task<ApiResult<PhotoThumbnail>>> ThumbnailAnswer { get; set; } =
        photoId => Task.FromResult(ApiResult<PhotoThumbnail>.Success(TestPhotos.Thumbnail(photoId)));

    /// <summary>The trip and photo of every thumbnail asked for, in call order.</summary>
    public List<(Guid TripId, Guid PhotoId)> ThumbnailRequests { get; } = [];

    public Task<ApiResult<IReadOnlyList<PhotoDto>>> GetPhotosAsync(Guid tripId, CancellationToken ct = default)
    {
        PhotoRequests.Add(tripId);
        PhotoTokens.Add(ct);
        return PhotosAnswer ?? Task.FromResult(PhotosResult);
    }

    public Task<ApiResult<PhotoThumbnail>> GetThumbnailAsync(Guid tripId, Guid photoId, CancellationToken ct = default)
    {
        ThumbnailRequests.Add((tripId, photoId));
        ThumbnailTokens.Add(ct);
        return ThumbnailAnswer(photoId);
    }

    /// <summary>The trip id and share token of every guest call for the photos, in call order.</summary>
    public List<(Guid TripId, string ShareToken)> SharedPhotoRequests { get; } = [];

    /// <summary>The trip, photo and share token of every guest call for a thumbnail, in call order.</summary>
    public List<(Guid TripId, Guid PhotoId, string ShareToken)> SharedThumbnailRequests { get; } = [];

    public Task<ApiResult<IReadOnlyList<PhotoDto>>> GetSharedPhotosAsync(
        Guid tripId,
        string shareToken,
        CancellationToken ct = default)
    {
        SharedPhotoRequests.Add((tripId, shareToken));
        return PhotosAnswer ?? Task.FromResult(PhotosResult);
    }

    public Task<ApiResult<PhotoThumbnail>> GetSharedThumbnailAsync(
        Guid tripId,
        Guid photoId,
        string shareToken,
        CancellationToken ct = default)
    {
        SharedThumbnailRequests.Add((tripId, photoId, shareToken));
        return ThumbnailAnswer(photoId);
    }

    public Task<ApiResult<SharedTripDto>> GetSharedTripAsync(string shareToken, CancellationToken ct = default)
    {
        SharedTripRequests.Add(shareToken);
        SharedTripTokens.Add(ct);
        return SharedTripAnswers.Dequeue();
    }

    /// <summary>Prepares the next answer to <see cref="GetSharedTripAsync"/>.</summary>
    public void AnswerSharedTrip(ApiResult<SharedTripDto> result) => SharedTripAnswers.Enqueue(Task.FromResult(result));

    public Task<ApiResult<IReadOnlyList<TrackPointDto>>> GetSharedRouteAsync(
        Guid tripId,
        string shareToken,
        CancellationToken ct = default)
    {
        SharedPartRequests.Add((tripId, shareToken));
        return RouteAnswer ?? Task.FromResult(RouteResult);
    }

    public Task<ApiResult<TrackSummaryDto>> GetSharedTrackSummaryAsync(
        Guid tripId,
        string shareToken,
        CancellationToken ct = default)
    {
        SharedPartRequests.Add((tripId, shareToken));
        return Task.FromResult(SummaryResult);
    }

    public Task<ApiResult<IReadOnlyList<MarkerDto>>> GetSharedMarkersAsync(
        Guid tripId,
        string shareToken,
        CancellationToken ct = default)
    {
        SharedPartRequests.Add((tripId, shareToken));
        return Task.FromResult(MarkersResult);
    }

    /// <summary>
    /// Answers to <see cref="GetAdminUsersAsync"/>, used up in order. A task that is not complete keeps the page
    /// waiting.
    /// </summary>
    public Queue<Task<ApiResult<PagedList<UserDto>>>> AdminUserAnswers { get; } = new();

    /// <summary>The queries passed to <see cref="GetAdminUsersAsync"/>, in call order.</summary>
    public List<ListUsersQuery> AdminUserQueries { get; } = [];

    /// <summary>Answers to <see cref="GetAdminTripsAsync"/>, used up in order.</summary>
    public Queue<Task<ApiResult<PagedList<ModerationTripDto>>>> AdminTripAnswers { get; } = new();

    /// <summary>The queries passed to <see cref="GetAdminTripsAsync"/>, in call order.</summary>
    public List<ListModerationTripsQuery> AdminTripQueries { get; } = [];

    /// <summary>Answers to <see cref="GetAdminStatisticsAsync"/>, used up in order.</summary>
    public Queue<Task<ApiResult<SystemStatisticsDto>>> StatisticsAnswers { get; } = new();

    /// <summary>How many times the statistics were asked for.</summary>
    public int StatisticsCalls { get; private set; }

    /// <summary>
    /// Answers to the four admin actions, used up in order; a call succeeds when none is left. A task that is not
    /// complete keeps the page waiting.
    /// </summary>
    public Queue<Task<ApiResult>> ActionAnswers { get; } = new();

    /// <summary>Every admin action called, as the action name and the id it was called for, in call order.</summary>
    public List<(string Action, Guid Id)> Actions { get; } = [];

    public Task<ApiResult<PagedList<UserDto>>> GetAdminUsersAsync(ListUsersQuery query, CancellationToken ct = default)
    {
        AdminUserQueries.Add(query);
        return AdminUserAnswers.Dequeue();
    }

    /// <summary>Prepares the next answer to <see cref="GetAdminUsersAsync"/>.</summary>
    public void AnswerAdminUsers(ApiResult<PagedList<UserDto>> result) =>
        AdminUserAnswers.Enqueue(Task.FromResult(result));

    public Task<ApiResult> BlockUserAsync(Guid userId, CancellationToken ct = default) => Act("block", userId);

    public Task<ApiResult> UnblockUserAsync(Guid userId, CancellationToken ct = default) => Act("unblock", userId);

    public Task<ApiResult<PagedList<ModerationTripDto>>> GetAdminTripsAsync(
        ListModerationTripsQuery query,
        CancellationToken ct = default)
    {
        AdminTripQueries.Add(query);
        return AdminTripAnswers.Dequeue();
    }

    /// <summary>Prepares the next answer to <see cref="GetAdminTripsAsync"/>.</summary>
    public void AnswerAdminTrips(ApiResult<PagedList<ModerationTripDto>> result) =>
        AdminTripAnswers.Enqueue(Task.FromResult(result));

    public Task<ApiResult> HideTripAsync(Guid tripId, CancellationToken ct = default) => Act("hide", tripId);

    public Task<ApiResult> RestoreTripAsync(Guid tripId, CancellationToken ct = default) => Act("restore", tripId);

    public Task<ApiResult<SystemStatisticsDto>> GetAdminStatisticsAsync(CancellationToken ct = default)
    {
        StatisticsCalls++;
        return StatisticsAnswers.Dequeue();
    }

    /// <summary>Prepares the next answer to <see cref="GetAdminStatisticsAsync"/>.</summary>
    public void AnswerStatistics(ApiResult<SystemStatisticsDto> result) =>
        StatisticsAnswers.Enqueue(Task.FromResult(result));

    private Task<ApiResult> Act(string action, Guid id)
    {
        Actions.Add((action, id));
        return ActionAnswers.Count > 0 ? ActionAnswers.Dequeue() : Task.FromResult(ApiResult.Success());
    }
}
