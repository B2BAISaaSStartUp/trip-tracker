using System.Net;
using TripTracker.SharedKernel.TripTracker.Administration;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Web.Models;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Services;

/// <summary>The calls behind the administrator's pages.</summary>
public class ApiClientAdminTests
{
    private static readonly Guid Id = Guid.Parse("3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01");

    [Theory]
    [InlineData("users", "GET", "api/admin/users?page=1&pageSize=20")]
    [InlineData("block", "PUT", "api/admin/users/3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01/block")]
    [InlineData("unblock", "DELETE", "api/admin/users/3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01/block")]
    [InlineData("trips", "GET", "api/admin/trips?page=1&pageSize=20")]
    [InlineData("hide", "PUT", "api/admin/trips/3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01/hidden")]
    [InlineData("restore", "DELETE", "api/admin/trips/3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01/hidden")]
    [InlineData("statistics", "GET", "api/admin/statistics")]
    public async Task Call_SignedIn_SendsTheRightMethodToItsRouteWithTheBearerToken(string call, string method, string route)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK);
        var session = new FakeAuthSession { AccessToken = "access-token" };

        await CallAsync(Client(new BearerTokenHandler(session) { InnerHandler = http }), call);

        Assert.Equal(new HttpMethod(method), http.Method);
        Assert.Equal($"http://api.test/{route}", http.RequestUri!.AbsoluteUri);
        Assert.Equal("Bearer access-token", http.Authorization);
        Assert.Null(http.RequestBody);
    }

    [Fact]
    public async Task GetAdminUsers_PageSizeAndSearch_SendsThemEscaped()
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK);

        await Client(http).GetAdminUsersAsync(new ListUsersQuery { Page = 3, PageSize = 50, Search = "a&b c" });

        Assert.Equal("http://api.test/api/admin/users?page=3&pageSize=50&search=a%26b%20c", http.RequestUri!.AbsoluteUri);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetAdminUsers_NoSearchText_LeavesTheSearchOut(string? search)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK);

        await Client(http).GetAdminUsersAsync(new ListUsersQuery { Search = search });

        Assert.DoesNotContain("search", http.RequestUri!.Query, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "&hidden=true")]
    [InlineData(false, "&hidden=false")]
    [InlineData(null, "")]
    public async Task GetAdminTrips_HiddenFilter_IsSentOnlyWhenSet(bool? hidden, string expected)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK);

        await Client(http).GetAdminTripsAsync(new ListModerationTripsQuery { Page = 2, PageSize = 10, Hidden = hidden });

        Assert.Equal($"http://api.test/api/admin/trips?page=2&pageSize=10{expected}", http.RequestUri!.AbsoluteUri);
    }

    [Theory]
    [InlineData("users")]
    [InlineData("block")]
    [InlineData("unblock")]
    [InlineData("trips")]
    [InlineData("hide")]
    [InlineData("restore")]
    [InlineData("statistics")]
    public async Task Call_NotAnAdministrator_ReturnsTheForbiddenErrorOfTheStatus(string call)
    {
        // The API answers 403 with an empty body when the signed-in account lacks the role.
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.Forbidden);

        var errors = await CallAsync(Client(http), call);

        var error = Assert.Single(errors);
        Assert.Equal("client.access.forbidden", error.Code);
        Assert.Equal(ErrorType.FORBIDDEN, error.Type);
    }

    [Theory]
    [InlineData("users")]
    [InlineData("block")]
    [InlineData("unblock")]
    [InlineData("trips")]
    [InlineData("hide")]
    [InlineData("restore")]
    [InlineData("statistics")]
    public async Task Call_NoToken_ReturnsTheUnauthorizedErrorOfTheStatus(string call)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.Unauthorized);

        var errors = await CallAsync(Client(http), call);

        var error = Assert.Single(errors);
        Assert.Equal("client.auth.required", error.Code);
        Assert.Equal(ErrorType.UNAUTHORIZED, error.Type);
    }

    [Theory]
    [InlineData("users")]
    [InlineData("block")]
    [InlineData("unblock")]
    [InlineData("trips")]
    [InlineData("hide")]
    [InlineData("restore")]
    [InlineData("statistics")]
    public async Task Call_ServerFailsWithoutBody_ReturnsErrorForTheStatus(string call)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.InternalServerError);

        var errors = await CallAsync(Client(http), call);

        Assert.Equal("client.server.error", Assert.Single(errors).Code);
    }

    [Theory]
    [InlineData("users")]
    [InlineData("block")]
    [InlineData("unblock")]
    [InlineData("trips")]
    [InlineData("hide")]
    [InlineData("restore")]
    [InlineData("statistics")]
    public async Task Call_ServerUnreachable_ReturnsNetworkError(string call)
    {
        var http = StubHttpMessageHandler.Throwing(new HttpRequestException("connection refused"));

        var errors = await CallAsync(Client(http), call);

        Assert.Equal("client.network.unreachable", Assert.Single(errors).Code);
    }

    [Theory]
    [InlineData("users")]
    [InlineData("block")]
    [InlineData("hide")]
    [InlineData("statistics")]
    public async Task Call_ServerInternalError_ReplacesTheServerMessage(string call)
    {
        var body = ServerResponses.Failed(Error.Internal("server.internal", "System.InvalidOperationException: secret"));
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.InternalServerError, body);

        var errors = await CallAsync(Client(http), call);

        var error = Assert.Single(errors);
        Assert.Equal("server.internal", error.Code);
        Assert.DoesNotContain("secret", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BlockUser_ServerRefusesAdministrator_KeepsTheErrorCode()
    {
        var body = ServerResponses.Failed(
            Error.Conflict("auth.admin.cannot.be.blocked", "An administrator account cannot be blocked"));
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.Conflict, body);

        var result = await Client(http).BlockUserAsync(Id);

        Assert.False(result.IsSuccess);
        var error = Assert.Single(result.Errors);
        Assert.Equal("auth.admin.cannot.be.blocked", error.Code);
        Assert.Equal(ErrorType.CONFLICT, error.Type);
    }

    [Fact]
    public async Task HideTrip_TripNotPublic_KeepsTheErrorCode()
    {
        var body = ServerResponses.Failed(Error.Conflict("trip.moderation.not.public", "Only public trips can be hidden"));
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.Conflict, body);

        var result = await Client(http).HideTripAsync(Id);

        Assert.Equal("trip.moderation.not.public", Assert.Single(result.Errors).Code);
    }

    [Theory]
    [InlineData("block")]
    [InlineData("unblock")]
    [InlineData("hide")]
    [InlineData("restore")]
    public async Task Action_ServerAnswersNoContent_Succeeds(string call)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.NoContent);

        var errors = await CallAsync(Client(http), call);

        Assert.Empty(errors);
    }

    [Fact]
    public async Task Action_SuccessStatusWithErrors_Fails()
    {
        var body = ServerResponses.Failed(Error.NotFound("trip.not.found", "Trip was not found"));
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, body);

        var result = await Client(http).RestoreTripAsync(Id);

        Assert.Equal("trip.not.found", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public async Task GetAdminUsers_Success_ReadsThePage()
    {
        var ann = TestAdmin.User("ann@example.com", "Ann");
        var root = TestAdmin.User("root@example.com", "Root", "Admin", blocked: true);
        var http = StubHttpMessageHandler.Responding(
            HttpStatusCode.OK,
            ServerResponses.Ok(TestAdmin.Page(2, 2, 5, ann, root)));

        var result = await Client(http).GetAdminUsersAsync(new ListUsersQuery { Page = 2, PageSize = 2 });

        Assert.True(result.IsSuccess);
        Assert.Equal([ann, root], result.Value.Items);
        Assert.Equal(5, result.Value.TotalCount);
        Assert.Equal(2, result.Value.Page);
        Assert.True(result.Value.HasNextPage);
    }

    [Fact]
    public async Task GetAdminTrips_Success_ReadsTheHiddenFlagAndTheAccessLevel()
    {
        var shown = TestAdmin.Trip("Lviv");
        var hidden = TestAdmin.Trip("Odesa", hidden: true, TripAccessLevel.Private);
        var http = StubHttpMessageHandler.Responding(
            HttpStatusCode.OK,
            ServerResponses.Ok(TestAdmin.Page(1, 20, 2, shown, hidden)));

        var result = await Client(http).GetAdminTripsAsync(new ListModerationTripsQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal([shown, hidden], result.Value.Items);
        Assert.Equal(TripAccessLevel.Private, result.Value.Items[1].AccessLevel);
        Assert.True(result.Value.Items[1].IsHidden);
    }

    [Fact]
    public async Task GetAdminStatistics_Success_ReadsTheTotals()
    {
        var http = StubHttpMessageHandler.Responding(
            HttpStatusCode.OK,
            ServerResponses.Ok(new SystemStatisticsDto(12, 34, 5_000_000_000)));

        var result = await Client(http).GetAdminStatisticsAsync();

        Assert.Equal(new SystemStatisticsDto(12, 34, 5_000_000_000), result.Value);
    }

    private static async Task<IReadOnlyList<ApiError>> CallAsync(IApiClient client, string call) => call switch
    {
        "users" => (await client.GetAdminUsersAsync(new ListUsersQuery())).Errors,
        "block" => (await client.BlockUserAsync(Id)).Errors,
        "unblock" => (await client.UnblockUserAsync(Id)).Errors,
        "trips" => (await client.GetAdminTripsAsync(new ListModerationTripsQuery())).Errors,
        "hide" => (await client.HideTripAsync(Id)).Errors,
        "restore" => (await client.RestoreTripAsync(Id)).Errors,
        "statistics" => (await client.GetAdminStatisticsAsync()).Errors,
        _ => throw new ArgumentOutOfRangeException(nameof(call), call, null),
    };

    private static ApiClient Client(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://api.test/") });
}
