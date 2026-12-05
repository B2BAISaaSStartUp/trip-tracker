using System.Net;
using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TripTracker.Api.Controllers;
using TripTracker.Api.Tests.Support;
using TripTracker.Markers.Contracts;
using TripTracker.SharedKernel.TripTracker.Markers;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.Trips.Contracts;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace TripTracker.Api.Tests.Controllers;

public class TripMarkersControllerTests : IDisposable
{
    private const string ShareToken = "abc-DEF_123";
    private const string List = "List";
    private const string Create = "Create";
    private const string Update = "Update";
    private const string Delete = "Delete";

    private static readonly Guid TripId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid MarkerId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid UserId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    private static readonly CreateMarkerRequest NewMarker = new("Rynok", null, MarkerCategory.Landmark, 49.84, 24.03);
    private static readonly UpdateMarkerRequest Change = new("Opera", "Evening", MarkerCategory.Other, 49.85, 24.02);

    private readonly CallLog _log = new();
    private readonly FakeTripAccess _access;
    private readonly FakeMarkers _markers;
    private readonly FakeCurrentUser _user = new() { Id = UserId };
    private readonly ControllerExchange _exchange = new();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly TripMarkersController _controller;

    public TripMarkersControllerTests()
    {
        _access = new FakeTripAccess(_log);
        _markers = new FakeMarkers(_log);
        _controller = _exchange.Attach(new TripMarkersController(_markers, _access, _user));
    }

    private CancellationToken Token => _cancellation.Token;

    public void Dispose()
    {
        _exchange.Dispose();
        _cancellation.Dispose();
    }

    [Theory]
    [InlineData(List, TripAccessKind.Read, ShareToken)]
    [InlineData(Create, TripAccessKind.Write, null)]
    [InlineData(Update, TripAccessKind.Write, null)]
    [InlineData(Delete, TripAccessKind.Write, null)]
    public async Task Action_AsksForAccessFirst_AndCallsTheServiceOnlyAfterTheAnswer(
        string operation,
        TripAccessKind kind,
        string? shareToken)
    {
        var decision = new TaskCompletionSource();
        _access.Decision = decision.Task;
        var asked = new TripAccessRequest(TripId, UserId, shareToken, kind);

        var running = RunAsync(operation);

        Assert.Equal(new object[] { asked }, _log.Calls);

        decision.SetResult();
        await running;

        Assert.Equal(new object[] { asked, ExpectedCall(operation) }, _log.Calls);
        Assert.All(_log.Tokens, token => Assert.Equal(Token, token));
    }

    // NotFound is the answer for another user's private trip; Forbidden for a visible trip the caller does not own.
    [Theory]
    [InlineData(List, ErrorType.NOT_FOUND, 404)]
    [InlineData(Create, ErrorType.NOT_FOUND, 404)]
    [InlineData(Create, ErrorType.FORBIDDEN, 403)]
    [InlineData(Update, ErrorType.NOT_FOUND, 404)]
    [InlineData(Update, ErrorType.FORBIDDEN, 403)]
    [InlineData(Delete, ErrorType.NOT_FOUND, 404)]
    [InlineData(Delete, ErrorType.FORBIDDEN, 403)]
    public async Task Action_WhenAccessIsRefused_AnswersWithTheRefusal_AndNeverCallsTheService(
        string operation,
        ErrorType type,
        int expected)
    {
        var refusal = Refusals.Of(type);
        _access.Refusal = refusal;

        var answer = await _exchange.ExecuteAsync(await RunAsync(operation));

        Assert.Equal(expected, answer.Status);
        Assert.Equal(refusal.Code, answer.ErrorCode);
        Assert.IsType<TripAccessRequest>(Assert.Single(_log.Calls));
    }

    [Fact]
    public async Task List_ByAGuest_AsksWithTheShareTokenAndNoUser()
    {
        _user.Id = null;

        await RunAsync(List);

        Assert.Equal(new TripAccessRequest(TripId, null, ShareToken, TripAccessKind.Read), _log.Calls[0]);
    }

    [Fact]
    public async Task List_ReturnsTheMarkersOfTheTrip()
    {
        var answer = await _exchange.ExecuteAsync(await RunAsync(List));

        Assert.Equal(StatusCodes.Status200OK, answer.Status);
        Assert.Equal(MarkerId, answer.Result[0].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Create_WhenTheMarkerIsCreated_Answers201WithItsLocation()
    {
        var answer = await _exchange.ExecuteAsync(await RunAsync(Create));

        Assert.Equal(StatusCodes.Status201Created, answer.Status);
        Assert.Equal($"/api/trips/{TripId}/markers/{MarkerId}", answer.Headers.Location);
        Assert.Equal(MarkerId, answer.Result.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Update_ReturnsTheChangedMarker()
    {
        var answer = await _exchange.ExecuteAsync(await RunAsync(Update));

        Assert.Equal(StatusCodes.Status200OK, answer.Status);
        Assert.Equal(MarkerId, answer.Result.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Delete_WhenTheMarkerIsDeleted_Answers204WithoutABody()
    {
        var answer = await _exchange.ExecuteAsync(await RunAsync(Delete));

        Assert.Equal(StatusCodes.Status204NoContent, answer.Status);
        Assert.Empty(answer.Body);
    }

    [Theory]
    [InlineData(List, ErrorType.NOT_FOUND, 404)]
    [InlineData(Create, ErrorType.VALIDATION, 400)]
    [InlineData(Update, ErrorType.NOT_FOUND, 404)]
    [InlineData(Delete, ErrorType.CONFLICT, 409)]
    public async Task Action_WhenTheServiceFails_AnswersWithItsError(string operation, ErrorType type, int expected)
    {
        var error = Refusals.Of(type);
        _markers.Failure = error;

        var answer = await _exchange.ExecuteAsync(await RunAsync(operation));

        Assert.Equal(expected, answer.Status);
        Assert.Equal(error.Code, answer.ErrorCode);
        Assert.False(answer.Headers.ContainsKey("Location"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task List_OverHttp_NeedsNoLogin_AndChecksTheShareTokenFromTheAddress(bool signedIn)
    {
        Guid? userId = signedIn ? UserId : null;
        using var host = await ApiTestHost.StartAsync(services =>
        {
            services.AddSingleton<ITripAccess>(_access);
            services.AddSingleton<IMarkerService>(_markers);
        });

        var response = await host.GetTestClient().SendAsync(
            ApiTestHost.Get($"/api/trips/{TripId}/markers?shareToken={ShareToken}", userId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            new object[]
            {
                new TripAccessRequest(TripId, userId, ShareToken, TripAccessKind.Read),
                ExpectedCall(List),
            },
            _log.Calls);
    }

    private static ServiceCall ExpectedCall(string operation) =>
        operation switch
        {
            List => new ServiceCall(List, TripId),
            Create => new ServiceCall(Create, TripId, Argument: NewMarker),
            Update => new ServiceCall(Update, TripId, MarkerId, Change),
            Delete => new ServiceCall(Delete, TripId, MarkerId),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

    private async Task<IResult> RunAsync(string operation) =>
        operation switch
        {
            List => await _controller.List(TripId, ShareToken, Token),
            Create => await _controller.Create(TripId, NewMarker, Token),
            Update => await _controller.Update(TripId, MarkerId, Change, Token),
            Delete => await _controller.Delete(TripId, MarkerId, Token),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

    private sealed class FakeMarkers : IMarkerService
    {
        private static readonly MarkerDto Marker = new(
            MarkerId,
            TripId,
            "Rynok",
            null,
            MarkerCategory.Landmark,
            49.84,
            24.03,
            null,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch);

        private readonly CallLog _log;

        public FakeMarkers(CallLog log)
        {
            _log = log;
        }

        public Error? Failure { get; set; }

        public Task<Result<MarkerDto, Error>> CreateAsync(
            Guid tripId,
            CreateMarkerRequest request,
            CancellationToken ct) =>
            Answer(new ServiceCall(TripMarkersControllerTests.Create, tripId, Argument: request), Marker, ct);

        public Task<Result<MarkerDto, Error>> UpdateAsync(
            Guid tripId,
            Guid markerId,
            UpdateMarkerRequest request,
            CancellationToken ct) =>
            Answer(new ServiceCall(TripMarkersControllerTests.Update, tripId, markerId, request), Marker, ct);

        public Task<UnitResult<Error>> DeleteAsync(Guid tripId, Guid markerId, CancellationToken ct)
        {
            _log.Add(new ServiceCall(TripMarkersControllerTests.Delete, tripId, markerId), ct);
            return Task.FromResult(Failure is { } error ? UnitResult.Failure(error) : UnitResult.Success<Error>());
        }

        public Task<Result<IReadOnlyList<MarkerDto>, Error>> ListAsync(Guid tripId, CancellationToken ct) =>
            Answer<IReadOnlyList<MarkerDto>>(new ServiceCall(List, tripId), [Marker], ct);

        private Task<Result<T, Error>> Answer<T>(ServiceCall call, T value, CancellationToken ct)
        {
            _log.Add(call, ct);
            return Task.FromResult(Failure is { } error
                ? Result.Failure<T, Error>(error)
                : Result.Success<T, Error>(value));
        }
    }
}
