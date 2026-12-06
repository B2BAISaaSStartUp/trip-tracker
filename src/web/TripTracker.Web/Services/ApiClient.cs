using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TripTracker.SharedKernel.TripTracker.Administration;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.Markers;
using TripTracker.SharedKernel.TripTracker.Photos;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Tracking;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Web.Models;

namespace TripTracker.Web.Services;

/// <summary><see cref="IApiClient"/> over <see cref="HttpClient"/>: sends a request and unwraps the envelope.</summary>
public sealed class ApiClient : IApiClient
{
    private const string ServerInternalCode = "server.internal";

    private readonly HttpClient _http;

    /// <summary>Creates a client. <paramref name="http"/> must have the API address as its base address.</summary>
    public ApiClient(HttpClient http)
    {
        _http = http;
    }

    /// <inheritdoc />
    public Task<ApiResult<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default) =>
        PostAsync<AuthResponse>("api/auth/register", request, ct);

    /// <inheritdoc />
    public Task<ApiResult<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default) =>
        PostAsync<AuthResponse>("api/auth/login", request, ct);

    /// <inheritdoc />
    public Task<ApiResult<PagedList<TripDto>>> GetTripsAsync(ListTripsQuery query, CancellationToken ct = default)
    {
        var newestFirst = query.NewestFirst ? "true" : "false";
        var route = $"api/trips?newestFirst={newestFirst}&page={query.Page}&pageSize={query.PageSize}";
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            route += $"&search={Uri.EscapeDataString(query.Search)}";
        }

        return GetAsync<PagedList<TripDto>>(route, ct);
    }

    /// <inheritdoc />
    public Task<ApiResult<TripDto>> GetTripAsync(Guid tripId, CancellationToken ct = default) =>
        GetAsync<TripDto>($"api/trips/{tripId}", ct);

    /// <inheritdoc />
    public Task<ApiResult<IReadOnlyList<TrackPointDto>>> GetSimplifiedRouteAsync(
        Guid tripId,
        CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<TrackPointDto>>($"api/trips/{tripId}/track?simplified=true", ct);

    /// <inheritdoc />
    public Task<ApiResult<TrackSummaryDto>> GetTrackSummaryAsync(Guid tripId, CancellationToken ct = default) =>
        GetAsync<TrackSummaryDto>($"api/trips/{tripId}/track/summary", ct);

    /// <inheritdoc />
    public Task<ApiResult<IReadOnlyList<MarkerDto>>> GetMarkersAsync(Guid tripId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<MarkerDto>>($"api/trips/{tripId}/markers", ct);

    /// <inheritdoc />
    public Task<ApiResult<IReadOnlyList<PhotoDto>>> GetPhotosAsync(Guid tripId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PhotoDto>>($"api/trips/{tripId}/photos", ct);

    /// <inheritdoc />
    public Task<ApiResult<PhotoThumbnail>> GetThumbnailAsync(
        Guid tripId,
        Guid photoId,
        CancellationToken ct = default) =>
        SendThumbnailAsync($"api/trips/{tripId}/photos/{photoId}/thumbnail", asGuest: false, ct);

    /// <inheritdoc />
    public Task<ApiResult<IReadOnlyList<PhotoDto>>> GetSharedPhotosAsync(
        Guid tripId,
        string shareToken,
        CancellationToken ct = default) =>
        GetAsGuestAsync<IReadOnlyList<PhotoDto>>(
            $"api/trips/{tripId}/photos?shareToken={Uri.EscapeDataString(shareToken)}",
            ct);

    /// <inheritdoc />
    public Task<ApiResult<PhotoThumbnail>> GetSharedThumbnailAsync(
        Guid tripId,
        Guid photoId,
        string shareToken,
        CancellationToken ct = default) =>
        SendThumbnailAsync(
            $"api/trips/{tripId}/photos/{photoId}/thumbnail?shareToken={Uri.EscapeDataString(shareToken)}",
            asGuest: true,
            ct);

    private async Task<ApiResult<PhotoThumbnail>> SendThumbnailAsync(string route, bool asGuest, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, route);
        if (asGuest)
        {
            request.Options.Set(GuestRequest.Mark, true);
        }

        try
        {
            // The headers first: a thumbnail that is too large or of a wrong type is never read.
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!IsSuccessStatus(response.StatusCode))
            {
                return ApiResult<PhotoThumbnail>.Failure(await ReadFailureAsync(response, ct));
            }

            return await ReadThumbnailAsync(response, ct);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            return ApiResult<PhotoThumbnail>.Failure([NetworkFailure]);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return ApiResult<PhotoThumbnail>.Failure([TimeoutFailure]);
        }
    }

    /// <inheritdoc />
    public Task<ApiResult<SharedTripDto>> GetSharedTripAsync(string shareToken, CancellationToken ct = default) =>
        GetAsGuestAsync<SharedTripDto>($"api/trips/shared/{Uri.EscapeDataString(shareToken)}", ct);

    /// <inheritdoc />
    public Task<ApiResult<IReadOnlyList<TrackPointDto>>> GetSharedRouteAsync(
        Guid tripId,
        string shareToken,
        CancellationToken ct = default) =>
        GetAsGuestAsync<IReadOnlyList<TrackPointDto>>(
            $"api/trips/{tripId}/track?simplified=true&shareToken={Uri.EscapeDataString(shareToken)}",
            ct);

    /// <inheritdoc />
    public Task<ApiResult<TrackSummaryDto>> GetSharedTrackSummaryAsync(
        Guid tripId,
        string shareToken,
        CancellationToken ct = default) =>
        GetAsGuestAsync<TrackSummaryDto>(
            $"api/trips/{tripId}/track/summary?shareToken={Uri.EscapeDataString(shareToken)}",
            ct);

    /// <inheritdoc />
    public Task<ApiResult<IReadOnlyList<MarkerDto>>> GetSharedMarkersAsync(
        Guid tripId,
        string shareToken,
        CancellationToken ct = default) =>
        GetAsGuestAsync<IReadOnlyList<MarkerDto>>(
            $"api/trips/{tripId}/markers?shareToken={Uri.EscapeDataString(shareToken)}",
            ct);

    /// <inheritdoc />
    public Task<ApiResult<PagedList<UserDto>>> GetAdminUsersAsync(ListUsersQuery query, CancellationToken ct = default)
    {
        var route = $"api/admin/users?page={query.Page}&pageSize={query.PageSize}";
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            route += $"&search={Uri.EscapeDataString(query.Search)}";
        }

        return GetAsync<PagedList<UserDto>>(route, ct);
    }

    /// <inheritdoc />
    public Task<ApiResult> BlockUserAsync(Guid userId, CancellationToken ct = default) =>
        SendActionAsync(new HttpRequestMessage(HttpMethod.Put, $"api/admin/users/{userId}/block"), ct);

    /// <inheritdoc />
    public Task<ApiResult> UnblockUserAsync(Guid userId, CancellationToken ct = default) =>
        SendActionAsync(new HttpRequestMessage(HttpMethod.Delete, $"api/admin/users/{userId}/block"), ct);

    /// <inheritdoc />
    public Task<ApiResult<PagedList<ModerationTripDto>>> GetAdminTripsAsync(
        ListModerationTripsQuery query,
        CancellationToken ct = default)
    {
        var route = $"api/admin/trips?page={query.Page}&pageSize={query.PageSize}";
        if (query.Hidden is { } hidden)
        {
            route += hidden ? "&hidden=true" : "&hidden=false";
        }

        return GetAsync<PagedList<ModerationTripDto>>(route, ct);
    }

    /// <inheritdoc />
    public Task<ApiResult> HideTripAsync(Guid tripId, CancellationToken ct = default) =>
        SendActionAsync(new HttpRequestMessage(HttpMethod.Put, $"api/admin/trips/{tripId}/hidden"), ct);

    /// <inheritdoc />
    public Task<ApiResult> RestoreTripAsync(Guid tripId, CancellationToken ct = default) =>
        SendActionAsync(new HttpRequestMessage(HttpMethod.Delete, $"api/admin/trips/{tripId}/hidden"), ct);

    /// <inheritdoc />
    public Task<ApiResult<SystemStatisticsDto>> GetAdminStatisticsAsync(CancellationToken ct = default) =>
        GetAsync<SystemStatisticsDto>("api/admin/statistics", ct);

    private Task<ApiResult<T>> GetAsync<T>(string route, CancellationToken ct)
        where T : class =>
        SendAsync<T>(new HttpRequestMessage(HttpMethod.Get, route), ct);

    private Task<ApiResult<T>> GetAsGuestAsync<T>(string route, CancellationToken ct)
        where T : class
    {
        var request = new HttpRequestMessage(HttpMethod.Get, route);
        request.Options.Set(GuestRequest.Mark, true);
        return SendAsync<T>(request, ct);
    }

    private Task<ApiResult<T>> PostAsync<T>(string route, object body, CancellationToken ct)
        where T : class =>
        SendAsync<T>(new HttpRequestMessage(HttpMethod.Post, route) { Content = JsonContent.Create(body) }, ct);

    private async Task<ApiResult<T>> SendAsync<T>(HttpRequestMessage request, CancellationToken ct)
        where T : class
    {
        var response = await TransportAsync(request, ct);
        return response.Failure is { } failure
            ? ApiResult<T>.Failure([failure])
            : Read<T>(response.Status, response.Body);
    }

    /// <summary>Sends a request whose success carries no value: the API answers 204 with an empty body.</summary>
    private async Task<ApiResult> SendActionAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var response = await TransportAsync(request, ct);
        if (response.Failure is { } failure)
        {
            return ApiResult.Failure([failure]);
        }

        if (Parse<object>(response.Body)?.Errors is { Count: > 0 } errors)
        {
            return ApiResult.Failure(errors.Select(Sanitize).ToList());
        }

        return IsSuccessStatus(response.Status) ? ApiResult.Success() : ApiResult.Failure([FromStatus(response.Status)]);
    }

    private async Task<RawResponse> TransportAsync(HttpRequestMessage request, CancellationToken ct)
    {
        using (request)
        {
            try
            {
                using var response = await _http.SendAsync(request, ct);
                var body = await response.Content.ReadAsStringAsync(ct);
                return new RawResponse(response.StatusCode, body, null);
            }
            catch (HttpRequestException)
            {
                // In the browser this also covers a request blocked by CORS.
                return Unanswered(NetworkFailure);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // HttpClient reports its own timeout as a cancellation.
                return Unanswered(TimeoutFailure);
            }
        }
    }

    private static ApiError NetworkFailure { get; } = new(
        "client.network.unreachable",
        "Could not reach the server. Check your connection and try again.",
        ErrorType.FAILURE);

    private static ApiError TimeoutFailure { get; } = new(
        "client.network.timeout",
        "The server took too long to answer. Try again.",
        ErrorType.FAILURE);

    private static RawResponse Unanswered(ApiError failure) => new(default, string.Empty, failure);

    /// <summary>The errors of an answer whose status is not a success: the envelope's, or those of the status.</summary>
    private static async Task<IReadOnlyList<ApiError>> ReadFailureAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var body = await response.Content.ReadAsStringAsync(ct);
        return Parse<object>(body)?.Errors is { Count: > 0 } errors
            ? errors.Select(Sanitize).ToList()
            : [FromStatus(response.StatusCode)];
    }

    private static async Task<ApiResult<PhotoThumbnail>> ReadThumbnailAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var mediaType = PhotoThumbnail.AllowedMediaTypes.FirstOrDefault(allowed =>
            string.Equals(allowed, response.Content.Headers.ContentType?.MediaType, StringComparison.OrdinalIgnoreCase));
        if (mediaType is null)
        {
            return ApiResult<PhotoThumbnail>.Failure([ThumbnailUnsupported]);
        }

        if (response.Content.Headers.ContentLength > PhotoThumbnail.MaxBytes)
        {
            return ApiResult<PhotoThumbnail>.Failure([ThumbnailTooLarge]);
        }

        // The declared length may be missing or wrong: the bytes are counted as they arrive.
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > PhotoThumbnail.MaxBytes)
            {
                return ApiResult<PhotoThumbnail>.Failure([ThumbnailTooLarge]);
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.Length == 0
            ? ApiResult<PhotoThumbnail>.Failure([FromStatus(response.StatusCode)])
            : ApiResult<PhotoThumbnail>.Success(
                new PhotoThumbnail($"data:{mediaType};base64,{Convert.ToBase64String(buffer.GetBuffer(), 0, (int)buffer.Length)}"));
    }

    private static ApiError ThumbnailUnsupported { get; } = new(
        "client.photo.unsupported",
        "The server sent an image that cannot be shown.",
        ErrorType.FAILURE);

    private static ApiError ThumbnailTooLarge { get; } = new(
        "client.photo.too.large",
        "The server sent an image that is too large to show.",
        ErrorType.FAILURE);

    private static bool IsSuccessStatus(HttpStatusCode status) => (int)status is >= 200 and < 300;

    private static ApiResult<T> Read<T>(HttpStatusCode status, string body)
        where T : class
    {
        var envelope = Parse<T>(body);
        if (envelope?.Errors is { Count: > 0 } errors)
        {
            return ApiResult<T>.Failure(errors.Select(Sanitize).ToList());
        }

        return IsSuccessStatus(status) && envelope?.Result is { } value
            ? ApiResult<T>.Success(value)
            : ApiResult<T>.Failure([FromStatus(status)]);
    }

    /// <summary>
    /// For an unexpected failure the API answers <c>server.internal</c> with a general message. The UI shows its own
    /// wording instead, so that whatever a server puts into that message never reaches the screen.
    /// </summary>
    private static ApiError Sanitize(ApiError error) =>
        error.Code == ServerInternalCode
            ? error with { Message = "Something went wrong on the server. Try again later." }
            : error;

    /// <summary>Returns <c>null</c> for a body that is empty or is not an envelope.</summary>
    private static ApiEnvelope<T>? Parse<T>(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ApiEnvelope<T>>(body, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Describes a response that carries no usable envelope. For example, the API answers a missing or
    /// expired token with 401 and an empty body.
    /// </summary>
    private static ApiError FromStatus(HttpStatusCode status) => status switch
    {
        HttpStatusCode.BadRequest => new(
            "client.request.invalid", "The server rejected the request.", ErrorType.VALIDATION),
        HttpStatusCode.Unauthorized => new(
            "client.auth.required", "You must be signed in to do this.", ErrorType.UNAUTHORIZED),
        HttpStatusCode.Forbidden => new(
            "client.access.forbidden", "You are not allowed to do this.", ErrorType.FORBIDDEN),
        HttpStatusCode.NotFound => new(
            "client.resource.not.found", "The requested item was not found.", ErrorType.NOT_FOUND),
        HttpStatusCode.Conflict => new(
            "client.request.conflict", "The request conflicts with the current data.", ErrorType.CONFLICT),
        HttpStatusCode.TooManyRequests => new(
            "client.requests.too.many", "Too many requests. Try again later.", ErrorType.TOO_MANY_REQUESTS),
        >= HttpStatusCode.InternalServerError => new(
            "client.server.error", "The server could not complete the request.", ErrorType.INTERNAL),
        _ => new(
            "client.response.invalid", "The server sent an unexpected response.", ErrorType.FAILURE),
    };

    /// <summary>What came back from the server, or why nothing did.</summary>
    private readonly record struct RawResponse(HttpStatusCode Status, string Body, ApiError? Failure);
}
