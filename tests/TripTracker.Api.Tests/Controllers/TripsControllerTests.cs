using System.Net;
using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TripTracker.Api.Controllers;
using TripTracker.Api.Tests.Support;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Trips.Contracts;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace TripTracker.Api.Tests.Controllers;

/// <summary>
/// The trips controller only maps HTTP to <see cref="ITripService"/>. Who may read or write a trip is decided inside
/// the Trips module, so these tests check what is passed on and how an answer reaches the client.
/// </summary>
public class TripsControllerTests : IDisposable
{
    private static readonly Guid TripId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private readonly FakeTripService _trips = new();
    private readonly ControllerExchange _exchange = new();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly TripsController _controller;

    public TripsControllerTests()
    {
        _controller = _exchange.Attach(new TripsController(_trips));
    }

    private CancellationToken Token => _cancellation.Token;

    public void Dispose()
    {
        _exchange.Dispose();
        _cancellation.Dispose();
    }

    [Fact]
    public async Task Create_WhenTheTripIsCreated_Answers201WithItsLocation()
    {
        var request = new CreateTripRequest("Alps", null, new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 2));

        var answer = await _exchange.ExecuteAsync(await _controller.Create(request, Token));

        Assert.Equal(StatusCodes.Status201Created, answer.Status);
        Assert.Equal($"/api/trips/{TripId}", answer.Headers.Location);
        Assert.Equal(TripId, answer.Result.GetProperty("id").GetGuid());
        Assert.Equal(new Call("Create", null, request, Token), Assert.Single(_trips.Calls));
    }

    [Fact]
    public async Task Create_WhenTheTripIsInvalid_Answers400WithoutALocation()
    {
        _trips.Failure = Error.Validation("trip.dates.invalid", "EndDate must not be earlier than StartDate", "EndDate");
        var request = new CreateTripRequest("Alps", null, new DateOnly(2026, 7, 2), new DateOnly(2026, 7, 1));

        var answer = await _exchange.ExecuteAsync(await _controller.Create(request, Token));

        Assert.Equal(StatusCodes.Status400BadRequest, answer.Status);
        Assert.Equal("trip.dates.invalid", answer.ErrorCode);
        Assert.False(answer.Headers.ContainsKey("Location"));
    }

    [Fact]
    public async Task List_PassesTheQueryOn_AndReturnsThePage()
    {
        var query = new ListTripsQuery { Search = "alp", Page = 2 };

        var answer = await _exchange.ExecuteAsync(await _controller.List(query, Token));

        Assert.Equal(StatusCodes.Status200OK, answer.Status);
        Assert.Equal(21, answer.Result.GetProperty("totalCount").GetInt64());
        Assert.Equal(TripId, answer.Result.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(new Call("List", null, query, Token), Assert.Single(_trips.Calls));
    }

    [Fact]
    public async Task Get_PassesTheIdOn_AndReturnsTheTrip()
    {
        var answer = await _exchange.ExecuteAsync(await _controller.Get(TripId, Token));

        Assert.Equal(StatusCodes.Status200OK, answer.Status);
        Assert.Equal("Alps", answer.Result.GetProperty("title").GetString());
        Assert.Equal(new Call("Get", TripId, null, Token), Assert.Single(_trips.Calls));
    }

    [Fact]
    public async Task Update_PassesTheIdAndTheRequestOn_AndReturnsTheTrip()
    {
        var request = new UpdateTripRequest("Alps", "Hike", new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 3));

        var answer = await _exchange.ExecuteAsync(await _controller.Update(TripId, request, Token));

        Assert.Equal(StatusCodes.Status200OK, answer.Status);
        Assert.Equal(TripId, answer.Result.GetProperty("id").GetGuid());
        Assert.Equal(new Call("Update", TripId, request, Token), Assert.Single(_trips.Calls));
    }

    [Fact]
    public async Task Delete_WhenTheTripIsDeleted_Answers204WithoutABody()
    {
        var answer = await _exchange.ExecuteAsync(await _controller.Delete(TripId, Token));

        Assert.Equal(StatusCodes.Status204NoContent, answer.Status);
        Assert.Empty(answer.Body);
        Assert.Equal(new Call("Delete", TripId, null, Token), Assert.Single(_trips.Calls));
    }

    [Theory]
    [InlineData(TripAccessLevel.Private)]
    [InlineData(TripAccessLevel.ByLink)]
    [InlineData(TripAccessLevel.Public)]
    public async Task ChangeAccessLevel_PassesTheIdAndTheLevelOn(TripAccessLevel level)
    {
        var answer = await _exchange.ExecuteAsync(
            await _controller.ChangeAccessLevel(TripId, new ChangeAccessLevelRequest(level), Token));

        Assert.Equal(StatusCodes.Status200OK, answer.Status);
        Assert.Equal(new Call("ChangeAccessLevel", TripId, level, Token), Assert.Single(_trips.Calls));
    }

    [Fact]
    public async Task GetShared_PassesTheTokenOn_AndReturnsNoOwnerOrToken()
    {
        var answer = await _exchange.ExecuteAsync(await _controller.GetShared("the-token", Token));

        Assert.Equal(StatusCodes.Status200OK, answer.Status);
        Assert.Equal(
            ["accessLevel", "description", "endDate", "id", "startDate", "title"],
            answer.Result.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(new Call("GetShared", null, "the-token", Token), Assert.Single(_trips.Calls));
    }

    // NotFound is what the module answers for another user's private trip; Forbidden for a trip the caller may see
    // but does not own.
    [Theory]
    [InlineData(nameof(TripsController.List), ErrorType.UNAUTHORIZED, 401)]
    [InlineData(nameof(TripsController.List), ErrorType.VALIDATION, 400)]
    [InlineData(nameof(TripsController.Get), ErrorType.NOT_FOUND, 404)]
    [InlineData(nameof(TripsController.Update), ErrorType.NOT_FOUND, 404)]
    [InlineData(nameof(TripsController.Update), ErrorType.FORBIDDEN, 403)]
    [InlineData(nameof(TripsController.Update), ErrorType.VALIDATION, 400)]
    [InlineData(nameof(TripsController.Delete), ErrorType.NOT_FOUND, 404)]
    [InlineData(nameof(TripsController.Delete), ErrorType.FORBIDDEN, 403)]
    [InlineData(nameof(TripsController.ChangeAccessLevel), ErrorType.NOT_FOUND, 404)]
    [InlineData(nameof(TripsController.ChangeAccessLevel), ErrorType.FORBIDDEN, 403)]
    [InlineData(nameof(TripsController.GetShared), ErrorType.NOT_FOUND, 404)]
    public async Task Action_WhenTheServiceRefuses_AnswersWithTheErrorsStatus(
        string action,
        ErrorType type,
        int expected)
    {
        var error = Refusals.Of(type);
        _trips.Failure = error;

        var answer = await _exchange.ExecuteAsync(await RunAsync(action));

        Assert.Equal(expected, answer.Status);
        Assert.Equal(error.Code, answer.ErrorCode);
        Assert.Single(_trips.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetShared_OverHttp_NeedsNoLogin_AndWorksWithOne(bool signedIn)
    {
        using var host = await ApiTestHost.StartAsync(services => services.AddSingleton<ITripService>(_trips));

        var response = await host.GetTestClient().SendAsync(
            ApiTestHost.Get("/api/trips/shared/abc-DEF_123", signedIn ? Guid.NewGuid() : null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("abc-DEF_123", Assert.Single(_trips.Calls).Argument);
    }

    private async Task<IResult> RunAsync(string action) =>
        action switch
        {
            nameof(TripsController.List) => await _controller.List(new ListTripsQuery(), Token),
            nameof(TripsController.Get) => await _controller.Get(TripId, Token),
            nameof(TripsController.Update) => await _controller.Update(
                TripId,
                new UpdateTripRequest("Alps", null, new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 2)),
                Token),
            nameof(TripsController.Delete) => await _controller.Delete(TripId, Token),
            nameof(TripsController.ChangeAccessLevel) => await _controller.ChangeAccessLevel(
                TripId,
                new ChangeAccessLevelRequest(TripAccessLevel.Public),
                Token),
            nameof(TripsController.GetShared) => await _controller.GetShared("the-token", Token),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };

    private sealed record Call(string Operation, Guid? TripId, object? Argument, CancellationToken Token);

    /// <summary>Records every call and answers with <see cref="Failure"/> when one is set.</summary>
    private sealed class FakeTripService : ITripService
    {
        private static readonly TripDto Trip = new(
            TripId,
            Guid.NewGuid(),
            "Alps",
            null,
            new DateOnly(2026, 7, 1),
            new DateOnly(2026, 7, 2),
            TripAccessLevel.ByLink,
            "the-token",
            false,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch);

        public Error? Failure { get; set; }

        public List<Call> Calls { get; } = [];

        public Task<Result<TripDto, Error>> CreateAsync(CreateTripRequest request, CancellationToken ct) =>
            Answer(new Call("Create", null, request, ct), Trip);

        public Task<Result<PagedList<TripDto>, Error>> ListAsync(ListTripsQuery query, CancellationToken ct) =>
            Answer(
                new Call("List", null, query, ct),
                new PagedList<TripDto> { Items = [Trip], TotalCount = 21, Page = 2, PageSize = 20 });

        public Task<Result<TripDto, Error>> GetAsync(Guid tripId, CancellationToken ct) =>
            Answer(new Call("Get", tripId, null, ct), Trip);

        public Task<Result<TripDto, Error>> UpdateAsync(Guid tripId, UpdateTripRequest request, CancellationToken ct) =>
            Answer(new Call("Update", tripId, request, ct), Trip);

        public Task<UnitResult<Error>> DeleteAsync(Guid tripId, CancellationToken ct)
        {
            Calls.Add(new Call("Delete", tripId, null, ct));
            return Task.FromResult(Failure is { } error
                ? UnitResult.Failure(error)
                : UnitResult.Success<Error>());
        }

        public Task<Result<TripDto, Error>> ChangeAccessLevelAsync(
            Guid tripId,
            TripAccessLevel level,
            CancellationToken ct) =>
            Answer(new Call("ChangeAccessLevel", tripId, level, ct), Trip);

        public Task<Result<SharedTripDto, Error>> GetByShareTokenAsync(string shareToken, CancellationToken ct) =>
            Answer(
                new Call("GetShared", null, shareToken, ct),
                new SharedTripDto(TripId, "Alps", null, Trip.StartDate, Trip.EndDate, TripAccessLevel.ByLink));

        private Task<Result<T, Error>> Answer<T>(Call call, T value)
        {
            Calls.Add(call);
            return Task.FromResult(Failure is { } error
                ? Result.Failure<T, Error>(error)
                : Result.Success<T, Error>(value));
        }
    }
}
