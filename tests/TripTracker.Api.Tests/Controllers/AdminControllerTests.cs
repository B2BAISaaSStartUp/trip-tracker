using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TripTracker.Administration.Contracts;
using TripTracker.Api.Controllers;
using TripTracker.SharedKernel.TripTracker.Administration;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace TripTracker.Api.Tests.Controllers;

public class AdminControllerTests : IDisposable
{
    private readonly FakeAdminService _admin = new();
    private readonly ServiceProvider _services = new ServiceCollection().AddLogging().BuildServiceProvider();
    private readonly DefaultHttpContext _http;
    private readonly AdminController _controller;

    public AdminControllerTests()
    {
        _http = new DefaultHttpContext { RequestServices = _services };
        _http.Response.Body = new MemoryStream();
        _controller = new AdminController(_admin)
        {
            ControllerContext = new ControllerContext { HttpContext = _http },
        };
    }

    public void Dispose() => _services.Dispose();

    private static IEnumerable<MethodInfo> Actions() =>
        typeof(AdminController).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);

    private async Task<(int Status, string Body)> ExecuteAsync(IResult result)
    {
        await result.ExecuteAsync(_http);
        return (_http.Response.StatusCode, Encoding.UTF8.GetString(((MemoryStream)_http.Response.Body).ToArray()));
    }

    private static string ErrorCode(string body)
    {
        using var json = JsonDocument.Parse(body);
        return json.RootElement.GetProperty("errors")[0].GetProperty("code").GetString()!;
    }

    // The names of the claims are the ones Identity puts in its tokens and tells ASP.NET Core to read.
    private static ClaimsPrincipal SignedInAs(string role) =>
        new(new ClaimsIdentity([new Claim("role", role)], "Bearer", "name", "role"));

    [Fact]
    public void Endpoints_AreExactlyTheAdminOnes()
    {
        var endpoints = Actions()
            .Select(a => a.GetCustomAttribute<HttpMethodAttribute>()!)
            .Select(http => $"{http.HttpMethods.Single()} {http.Template}")
            .Order(StringComparer.Ordinal);
        var route = typeof(AdminController).GetCustomAttribute<RouteAttribute>(inherit: true)!;

        Assert.Equal("api/[controller]", route.Template);
        Assert.Equal(
            [
                "DELETE trips/{tripId:guid}/hidden",
                "DELETE users/{userId:guid}/block",
                "GET statistics",
                "GET trips",
                "GET users",
                "PUT trips/{tripId:guid}/hidden",
                "PUT users/{userId:guid}/block",
            ],
            endpoints);
    }

    [Fact]
    public void EveryEndpoint_RequiresTheAdminRole()
    {
        Assert.Null(typeof(AdminController).GetCustomAttribute<AllowAnonymousAttribute>(inherit: true));
        Assert.All(Actions(), action =>
        {
            Assert.Equal("Admin", action.GetCustomAttribute<AuthorizeAttribute>()?.Roles);
            Assert.Null(action.GetCustomAttribute<AllowAnonymousAttribute>());
        });
    }

    [Theory]
    [InlineData("Admin", true)]
    [InlineData("User", false)]
    [InlineData("admin", false)]
    public async Task EveryEndpoint_AdmitsOnlyAnAdministrator(string role, bool admitted)
    {
        await using var services = new ServiceCollection().AddLogging().AddAuthorizationCore().BuildServiceProvider();
        var authorization = services.GetRequiredService<IAuthorizationService>();
        var policies = new DefaultAuthorizationPolicyProvider(Options.Create(new AuthorizationOptions()));

        foreach (var action in Actions())
        {
            var policy = await AuthorizationPolicy.CombineAsync(
                policies,
                action.GetCustomAttributes<AuthorizeAttribute>());

            var result = await authorization.AuthorizeAsync(SignedInAs(role), policy!);

            Assert.Equal(admitted, result.Succeeded);
        }
    }

    [Fact]
    public async Task ListUsers_PassesTheQueryOn_AndReturnsThePageInAnEnvelope()
    {
        var user = new UserDto(Guid.NewGuid(), "ann@example.test", "Ann", "User", true, DateTimeOffset.UnixEpoch);
        _admin.Users = new PagedList<UserDto> { Items = [user], TotalCount = 1, Page = 1, PageSize = 20 };
        var query = new ListUsersQuery { Search = "ann" };

        var (status, body) = await ExecuteAsync(await _controller.ListUsers(query, CancellationToken.None));

        Assert.Equal(StatusCodes.Status200OK, status);
        Assert.Same(query, _admin.UsersQuery);
        using var json = JsonDocument.Parse(body);
        var item = json.RootElement.GetProperty("result").GetProperty("items")[0];
        Assert.Equal("ann@example.test", item.GetProperty("email").GetString());
        Assert.True(item.GetProperty("isBlocked").GetBoolean());
    }

    [Fact]
    public async Task ListUsers_WithAnInvalidQuery_Answers400()
    {
        _admin.Users = Error.Validation("value.is.invalid", "PageSize is invalid", "PageSize");

        var (status, body) = await ExecuteAsync(
            await _controller.ListUsers(new ListUsersQuery { PageSize = 101 }, CancellationToken.None));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.Equal("value.is.invalid", ErrorCode(body));
    }

    [Fact]
    public async Task ListTrips_PassesTheQueryOn_AndReturnsOnlyTheModerationDetails()
    {
        var trip = new ModerationTripDto(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Carpathians",
            "Hoverla",
            new DateOnly(2026, 5, 1),
            new DateOnly(2026, 5, 9),
            TripAccessLevel.Public,
            true,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch);
        _admin.Trips = new PagedList<ModerationTripDto> { Items = [trip], TotalCount = 1, Page = 1, PageSize = 20 };
        var query = new ListModerationTripsQuery { Hidden = true };

        var (status, body) = await ExecuteAsync(await _controller.ListTrips(query, CancellationToken.None));

        Assert.Equal(StatusCodes.Status200OK, status);
        Assert.Same(query, _admin.TripsQuery);
        using var json = JsonDocument.Parse(body);
        var item = json.RootElement.GetProperty("result").GetProperty("items")[0];
        Assert.Equal(
            [
                "accessLevel", "createdAt", "description", "endDate", "id", "isHidden", "ownerId", "startDate",
                "title", "updatedAt",
            ],
            item.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task ListTrips_WithAnInvalidQuery_Answers400()
    {
        _admin.Trips = Error.Validation("value.too.large", "Page is too large", "Page");

        var (status, body) = await ExecuteAsync(
            await _controller.ListTrips(new ListModerationTripsQuery(), CancellationToken.None));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.Equal("value.too.large", ErrorCode(body));
    }

    [Theory]
    [InlineData(nameof(AdminController.BlockUser))]
    [InlineData(nameof(AdminController.UnblockUser))]
    [InlineData(nameof(AdminController.HideTrip))]
    [InlineData(nameof(AdminController.RestoreTrip))]
    public async Task Change_WhenItSucceeds_Answers204_ForTheGivenId(string action)
    {
        var id = Guid.NewGuid();

        var (status, body) = await ExecuteAsync(await ChangeAsync(action, id));

        Assert.Equal(StatusCodes.Status204NoContent, status);
        Assert.Empty(body);
        Assert.Equal((action, id), Assert.Single(_admin.Changes));
    }

    [Theory]
    [InlineData(nameof(AdminController.BlockUser), ErrorType.NOT_FOUND, "auth.user.not.found", 404)]
    [InlineData(nameof(AdminController.BlockUser), ErrorType.CONFLICT, "auth.admin.cannot.be.blocked", 409)]
    [InlineData(nameof(AdminController.BlockUser), ErrorType.CONFLICT, "auth.user.changed.concurrently", 409)]
    [InlineData(nameof(AdminController.UnblockUser), ErrorType.NOT_FOUND, "auth.user.not.found", 404)]
    [InlineData(nameof(AdminController.UnblockUser), ErrorType.CONFLICT, "auth.user.changed.concurrently", 409)]
    [InlineData(nameof(AdminController.HideTrip), ErrorType.NOT_FOUND, "trip.not.found", 404)]
    [InlineData(nameof(AdminController.HideTrip), ErrorType.CONFLICT, "trip.moderation.not.public", 409)]
    [InlineData(nameof(AdminController.RestoreTrip), ErrorType.NOT_FOUND, "trip.not.found", 404)]
    public async Task Change_WhenItFails_AnswersWithTheErrorsStatus(
        string action,
        ErrorType type,
        string code,
        int expected)
    {
        _admin.ChangeAnswer = type == ErrorType.NOT_FOUND
            ? Error.NotFound(code, "Message")
            : Error.Conflict(code, "Message");

        var (status, body) = await ExecuteAsync(await ChangeAsync(action, Guid.NewGuid()));

        Assert.Equal(expected, status);
        Assert.Equal(code, ErrorCode(body));
    }

    [Fact]
    public async Task GetStatistics_ReturnsExactlyTheThreeTotals()
    {
        _admin.Statistics = new SystemStatisticsDto(12, 34, 5368709120);

        var (status, body) = await ExecuteAsync(await _controller.GetStatistics(CancellationToken.None));

        Assert.Equal(StatusCodes.Status200OK, status);
        Assert.Contains(
            "\"result\":{\"userCount\":12,\"tripCount\":34,\"storageBytes\":5368709120}",
            body,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetStatistics_WhenASourceFails_PassesItsErrorThrough()
    {
        _admin.Statistics = Error.Failure("storage.statistics.unavailable", "The storage total is not available");

        var (status, body) = await ExecuteAsync(await _controller.GetStatistics(CancellationToken.None));

        Assert.Equal(StatusCodes.Status500InternalServerError, status);
        Assert.Equal("storage.statistics.unavailable", ErrorCode(body));
    }

    private async Task<IResult> ChangeAsync(string action, Guid id) =>
        action switch
        {
            nameof(AdminController.BlockUser) => await _controller.BlockUser(id, CancellationToken.None),
            nameof(AdminController.UnblockUser) => await _controller.UnblockUser(id, CancellationToken.None),
            nameof(AdminController.HideTrip) => await _controller.HideTrip(id, CancellationToken.None),
            nameof(AdminController.RestoreTrip) => await _controller.RestoreTrip(id, CancellationToken.None),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };

    private sealed class FakeAdminService : IAdminService
    {
        public Result<PagedList<UserDto>, Error> Users { get; set; } = new PagedList<UserDto>();

        public Result<PagedList<ModerationTripDto>, Error> Trips { get; set; } = new PagedList<ModerationTripDto>();

        public Result<SystemStatisticsDto, Error> Statistics { get; set; }

        public UnitResult<Error> ChangeAnswer { get; set; } = UnitResult.Success<Error>();

        public ListUsersQuery? UsersQuery { get; private set; }

        public ListModerationTripsQuery? TripsQuery { get; private set; }

        public List<(string Action, Guid Id)> Changes { get; } = [];

        public Task<Result<PagedList<UserDto>, Error>> ListUsersAsync(ListUsersQuery query, CancellationToken ct)
        {
            UsersQuery = query;
            return Task.FromResult(Users);
        }

        public Task<UnitResult<Error>> BlockUserAsync(Guid userId, CancellationToken ct) =>
            Change(nameof(AdminController.BlockUser), userId);

        public Task<UnitResult<Error>> UnblockUserAsync(Guid userId, CancellationToken ct) =>
            Change(nameof(AdminController.UnblockUser), userId);

        public Task<Result<PagedList<ModerationTripDto>, Error>> ListTripsAsync(
            ListModerationTripsQuery query,
            CancellationToken ct)
        {
            TripsQuery = query;
            return Task.FromResult(Trips);
        }

        public Task<UnitResult<Error>> HideTripAsync(Guid tripId, CancellationToken ct) =>
            Change(nameof(AdminController.HideTrip), tripId);

        public Task<UnitResult<Error>> RestoreTripAsync(Guid tripId, CancellationToken ct) =>
            Change(nameof(AdminController.RestoreTrip), tripId);

        public Task<Result<SystemStatisticsDto, Error>> GetStatisticsAsync(CancellationToken ct) =>
            Task.FromResult(Statistics);

        private Task<UnitResult<Error>> Change(string action, Guid id)
        {
            Changes.Add((action, id));
            return Task.FromResult(ChangeAnswer);
        }
    }
}
