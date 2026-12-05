using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.Markers;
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
        return RouteAnswer ?? Task.FromResult(RouteResult);
    }

    public Task<ApiResult<TrackSummaryDto>> GetTrackSummaryAsync(Guid tripId, CancellationToken ct = default)
    {
        TripPartRequests.Add(tripId);
        return Task.FromResult(SummaryResult);
    }

    public Task<ApiResult<IReadOnlyList<MarkerDto>>> GetMarkersAsync(Guid tripId, CancellationToken ct = default)
    {
        TripPartRequests.Add(tripId);
        return Task.FromResult(MarkersResult);
    }
}
