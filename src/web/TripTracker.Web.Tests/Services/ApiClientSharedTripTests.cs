using System.Net;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Web.Models;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Services;

/// <summary>The calls behind the guest page of a shared trip.</summary>
public class ApiClientSharedTripTests
{
    private static readonly Guid TripId = Guid.Parse("3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01");

    [Theory]
    [InlineData("trip", "/shared/To_ken-1")]
    [InlineData("route", "/3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01/track?simplified=true&shareToken=To_ken-1")]
    [InlineData("summary", "/3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01/track/summary?shareToken=To_ken-1")]
    [InlineData("markers", "/3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01/markers?shareToken=To_ken-1")]
    public async Task Call_SignedOut_SendsGetWithTheShareTokenAndNoAuthorization(string call, string suffix)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK);
        var session = new FakeAuthSession();

        await CallAsync(Client(new BearerTokenHandler(session) { InnerHandler = http }), call, "To_ken-1");

        Assert.Equal(HttpMethod.Get, http.Method);
        Assert.Equal($"http://api.test/api/trips{suffix}", http.RequestUri!.AbsoluteUri);
        Assert.Null(http.Authorization);
        Assert.Null(http.RequestBody);
    }

    [Theory]
    [InlineData("trip")]
    [InlineData("route")]
    [InlineData("summary")]
    [InlineData("markers")]
    public async Task Call_SignedIn_StillGoesOutAsAGuest(string call)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK);
        var session = new FakeAuthSession { AccessToken = "access-token" };

        await CallAsync(Client(new BearerTokenHandler(session) { InnerHandler = http }), call, "token");

        Assert.Null(http.Authorization);
    }

    [Theory]
    [InlineData("trip")]
    [InlineData("route")]
    [InlineData("summary")]
    [InlineData("markers")]
    public async Task Call_Unauthorized_KeepsTheSession(string call)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.Unauthorized);
        var session = new FakeAuthSession { AccessToken = "access-token" };

        await CallAsync(Client(new BearerTokenHandler(session) { InnerHandler = http }), call, "token");

        Assert.Equal(0, session.SignOuts);
    }

    [Theory]
    [InlineData("trip", "/api/trips/shared/a%20b%2Fc%26d%3De%23f")]
    [InlineData("route", "&shareToken=a%20b%2Fc%26d%3De%23f")]
    [InlineData("summary", "?shareToken=a%20b%2Fc%26d%3De%23f")]
    [InlineData("markers", "?shareToken=a%20b%2Fc%26d%3De%23f")]
    public async Task Call_TokenWithReservedCharacters_IsEscaped(string call, string ending)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK);

        await CallAsync(Client(http), call, "a b/c&d=e#f");

        Assert.EndsWith(ending, http.RequestUri!.AbsoluteUri, StringComparison.Ordinal);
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

        var errors = await CallAsync(Client(http), call, "token");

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

        var errors = await CallAsync(Client(http), call, "token");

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

        var errors = await CallAsync(Client(http), call, "token");

        Assert.Equal("client.network.unreachable", Assert.Single(errors).Code);
    }

    [Fact]
    public async Task GetSharedTrip_Success_ReadsTheGuestView()
    {
        var trip = new SharedTripDto(
            TripId, "Lviv", "Old town.", new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 9), TripAccessLevel.ByLink);
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, ServerResponses.Ok(trip));

        var result = await Client(http).GetSharedTripAsync("token");

        Assert.Equal(trip, result.Value);
    }

    private static async Task<IReadOnlyList<ApiError>> CallAsync(IApiClient client, string call, string token) =>
        call switch
        {
            "trip" => (await client.GetSharedTripAsync(token)).Errors,
            "route" => (await client.GetSharedRouteAsync(TripId, token)).Errors,
            "summary" => (await client.GetSharedTrackSummaryAsync(TripId, token)).Errors,
            "markers" => (await client.GetSharedMarkersAsync(TripId, token)).Errors,
            _ => throw new ArgumentOutOfRangeException(nameof(call), call, null),
        };

    private static ApiClient Client(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://api.test/") });
}
