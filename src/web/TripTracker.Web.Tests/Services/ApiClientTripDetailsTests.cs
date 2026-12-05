using System.Net;
using TripTracker.SharedKernel.TripTracker.Markers;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Tracking;
using TripTracker.Web.Models;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Services;

/// <summary>The calls behind the page of one trip.</summary>
public class ApiClientTripDetailsTests
{
    private static readonly Guid TripId = Guid.Parse("3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01");

    [Theory]
    [InlineData("trip", "")]
    [InlineData("route", "/track?simplified=true")]
    [InlineData("summary", "/track/summary")]
    [InlineData("markers", "/markers")]
    public async Task Call_SignedIn_SendsGetToItsRouteWithTheBearerToken(string call, string suffix)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK);
        var session = new FakeAuthSession { AccessToken = "access-token" };

        await CallAsync(Client(new BearerTokenHandler(session) { InnerHandler = http }), call);

        Assert.Equal(HttpMethod.Get, http.Method);
        Assert.Equal($"http://api.test/api/trips/{TripId}{suffix}", http.RequestUri!.AbsoluteUri);
        Assert.Equal("Bearer access-token", http.Authorization);
        Assert.Null(http.RequestBody);
    }

    [Theory]
    [InlineData("trip")]
    [InlineData("route")]
    [InlineData("summary")]
    [InlineData("markers")]
    public async Task Call_TripNotFound_KeepsTheApiError(string call)
    {
        var body = ServerResponses.Failed(Error.NotFound("trip.not.found", "Trip was not found"));
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.NotFound, body);

        var errors = await CallAsync(Client(http), call);

        var error = Assert.Single(errors);
        Assert.Equal("trip.not.found", error.Code);
        Assert.Equal(ErrorType.NOT_FOUND, error.Type);
    }

    [Theory]
    [InlineData("trip")]
    [InlineData("route")]
    [InlineData("summary")]
    [InlineData("markers")]
    public async Task Call_EmptyServerError_ReturnsErrorForTheStatus(string call)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.InternalServerError);

        var errors = await CallAsync(Client(http), call);

        Assert.Equal("client.server.error", Assert.Single(errors).Code);
    }

    [Theory]
    [InlineData("trip")]
    [InlineData("route")]
    [InlineData("summary")]
    [InlineData("markers")]
    public async Task Call_ServerUnreachable_ReturnsNetworkError(string call)
    {
        var http = StubHttpMessageHandler.Throwing(new HttpRequestException("connection refused"));

        var errors = await CallAsync(Client(http), call);

        Assert.Equal("client.network.unreachable", Assert.Single(errors).Code);
    }

    [Fact]
    public async Task GetTrip_Success_ReadsTheTrip()
    {
        var trip = TestTrips.Trip("Lviv", new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 9));
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, ServerResponses.Ok(trip));

        var result = await Client(http).GetTripAsync(trip.Id);

        Assert.Equal(trip, result.Value);
    }

    [Fact]
    public async Task GetSimplifiedRoute_Success_ReadsThePointsInOrder()
    {
        TrackPointDto[] points =
        [
            new(Guid.NewGuid(), 49.84, 24.03, 296.5, 8, new DateTimeOffset(2026, 7, 1, 9, 0, 0, TimeSpan.Zero)),
            new(Guid.NewGuid(), 49.85, 24.04, null, null, new DateTimeOffset(2026, 7, 1, 9, 5, 0, TimeSpan.Zero)),
        ];
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, ServerResponses.Ok(points));

        var result = await Client(http).GetSimplifiedRouteAsync(TripId);

        Assert.Equal(points, result.Value);
    }

    [Fact]
    public async Task GetSimplifiedRoute_NothingRecorded_IsAnEmptySuccess()
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, ServerResponses.Ok(Array.Empty<TrackPointDto>()));

        var result = await Client(http).GetSimplifiedRouteAsync(TripId);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task GetTrackSummary_WithoutPoints_ReadsNullTimes()
    {
        const string body = """
            {"result":{"distanceKm":0,"pointCount":0,"startedAt":null,"endedAt":null,"movingSeconds":0},"errors":null,"isError":false}
            """;
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, body);

        var result = await Client(http).GetTrackSummaryAsync(TripId);

        Assert.Equal(new TrackSummaryDto(0, 0, null, null, 0), result.Value);
    }

    [Fact]
    public async Task GetMarkers_Success_ReadsCategoryNamesAndOptionalVisitDates()
    {
        const string body = """
            {"result":[
              {"id":"11111111-1111-1111-1111-111111111111","tripId":"3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01",
               "title":"Hostel","description":null,"category":"Lodging","latitude":49.84,"longitude":24.03,
               "visitDate":"2026-07-02","createdAt":"2026-07-02T10:00:00+00:00","updatedAt":"2026-07-02T10:00:00+00:00"},
              {"id":"22222222-2222-2222-2222-222222222222","tripId":"3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01",
               "title":"Peak","description":"Windy","category":"Nature","latitude":48.16,"longitude":24.50,
               "visitDate":null,"createdAt":"2026-07-03T10:00:00+00:00","updatedAt":"2026-07-03T10:00:00+00:00"}
            ],"errors":null,"isError":false}
            """;
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, body);

        var result = await Client(http).GetMarkersAsync(TripId);

        Assert.Equal(
            [(MarkerCategory.Lodging, new DateOnly(2026, 7, 2)), (MarkerCategory.Nature, (DateOnly?)null)],
            result.Value.Select(m => (m.Category, m.VisitDate)));
    }

    private static async Task<IReadOnlyList<ApiError>> CallAsync(IApiClient client, string call) => call switch
    {
        "trip" => (await client.GetTripAsync(TripId)).Errors,
        "route" => (await client.GetSimplifiedRouteAsync(TripId)).Errors,
        "summary" => (await client.GetTrackSummaryAsync(TripId)).Errors,
        "markers" => (await client.GetMarkersAsync(TripId)).Errors,
        _ => throw new ArgumentOutOfRangeException(nameof(call), call, null),
    };

    private static ApiClient Client(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://api.test/") });
}
