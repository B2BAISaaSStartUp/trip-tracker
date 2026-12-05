using System.Net;
using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TripTracker.Api.Controllers;
using TripTracker.Api.Tests.Support;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Tracking;
using TripTracker.Tracking.Contracts;
using TripTracker.Trips.Contracts;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace TripTracker.Api.Tests.Controllers;

public class TripTrackControllerTests : IDisposable
{
    private const string ShareToken = "abc-DEF_123";
    private const string Upload = "UploadPoints";
    private const string FullRoute = "GetRoute";
    private const string SimplifiedRoute = "GetSimplifiedRoute";
    private const string Summary = "GetSummary";
    private const string Finish = "FinishRecording";

    private static readonly Guid TripId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid UserId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    private static readonly UploadTrackPointsRequest Batch = new(
        [new TrackPointRequest(Guid.NewGuid(), 49.84, 24.03, null, null, DateTimeOffset.UnixEpoch)]);

    private readonly CallLog _log = new();
    private readonly FakeTripAccess _access;
    private readonly FakeTracking _tracking;
    private readonly FakeCurrentUser _user = new() { Id = UserId };
    private readonly ControllerExchange _exchange = new();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly TripTrackController _controller;

    public TripTrackControllerTests()
    {
        _access = new FakeTripAccess(_log);
        _tracking = new FakeTracking(_log);
        _controller = _exchange.Attach(new TripTrackController(_tracking, _access, _user));
    }

    private CancellationToken Token => _cancellation.Token;

    public void Dispose()
    {
        _exchange.Dispose();
        _cancellation.Dispose();
    }

    [Theory]
    [InlineData(Upload, TripAccessKind.Write, null)]
    [InlineData(FullRoute, TripAccessKind.Read, ShareToken)]
    [InlineData(SimplifiedRoute, TripAccessKind.Read, ShareToken)]
    [InlineData(Summary, TripAccessKind.Read, ShareToken)]
    [InlineData(Finish, TripAccessKind.Write, null)]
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

        var argument = operation == Upload ? Batch : null;
        Assert.Equal(new object[] { asked, new ServiceCall(operation, TripId, Argument: argument) }, _log.Calls);
        Assert.All(_log.Tokens, token => Assert.Equal(Token, token));
    }

    // NotFound is the answer for another user's private trip; Forbidden for a visible trip the caller does not own.
    [Theory]
    [InlineData(Upload, ErrorType.NOT_FOUND, 404)]
    [InlineData(Upload, ErrorType.FORBIDDEN, 403)]
    [InlineData(FullRoute, ErrorType.NOT_FOUND, 404)]
    [InlineData(SimplifiedRoute, ErrorType.NOT_FOUND, 404)]
    [InlineData(Summary, ErrorType.NOT_FOUND, 404)]
    [InlineData(Finish, ErrorType.NOT_FOUND, 404)]
    [InlineData(Finish, ErrorType.FORBIDDEN, 403)]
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

    [Theory]
    [InlineData(FullRoute)]
    [InlineData(SimplifiedRoute)]
    [InlineData(Summary)]
    public async Task Read_ByAGuest_AsksWithTheShareTokenAndNoUser(string operation)
    {
        _user.Id = null;

        await RunAsync(operation);

        Assert.Equal(new TripAccessRequest(TripId, null, ShareToken, TripAccessKind.Read), _log.Calls[0]);
    }

    [Fact]
    public async Task UploadPoints_WhenStored_AnswersWithTheCounts()
    {
        var answer = await _exchange.ExecuteAsync(await RunAsync(Upload));

        Assert.Equal(StatusCodes.Status200OK, answer.Status);
        Assert.Equal(1, answer.Result.GetProperty("stored").GetInt32());
    }

    [Theory]
    [InlineData(FullRoute, FakeTracking.FullLatitude)]
    [InlineData(SimplifiedRoute, FakeTracking.SimplifiedLatitude)]
    public async Task GetRoute_ReturnsTheRouteThatWasAskedFor(string operation, double latitude)
    {
        var answer = await _exchange.ExecuteAsync(await RunAsync(operation));

        Assert.Equal(StatusCodes.Status200OK, answer.Status);
        Assert.Equal(latitude, answer.Result[0].GetProperty("latitude").GetDouble());
    }

    [Fact]
    public async Task GetSummary_ReturnsTheStatisticsOfTheRoute()
    {
        var answer = await _exchange.ExecuteAsync(await RunAsync(Summary));

        Assert.Equal(StatusCodes.Status200OK, answer.Status);
        Assert.Equal(1.5, answer.Result.GetProperty("distanceKm").GetDouble());
    }

    [Fact]
    public async Task Finish_WhenTheRouteIsSimplified_Answers204WithoutABody()
    {
        var answer = await _exchange.ExecuteAsync(await RunAsync(Finish));

        Assert.Equal(StatusCodes.Status204NoContent, answer.Status);
        Assert.Empty(answer.Body);
    }

    [Theory]
    [InlineData(Upload, ErrorType.VALIDATION, 400)]
    [InlineData(FullRoute, ErrorType.NOT_FOUND, 404)]
    [InlineData(SimplifiedRoute, ErrorType.NOT_FOUND, 404)]
    [InlineData(Summary, ErrorType.NOT_FOUND, 404)]
    [InlineData(Finish, ErrorType.CONFLICT, 409)]
    public async Task Action_WhenTheServiceFails_AnswersWithItsError(string operation, ErrorType type, int expected)
    {
        var error = Refusals.Of(type);
        _tracking.Failure = error;

        var answer = await _exchange.ExecuteAsync(await RunAsync(operation));

        Assert.Equal(expected, answer.Status);
        Assert.Equal(error.Code, answer.ErrorCode);
    }

    [Theory]
    [InlineData("track?shareToken=" + ShareToken, FullRoute)]
    [InlineData("track?shareToken=" + ShareToken + "&simplified=true", SimplifiedRoute)]
    [InlineData("track/summary?shareToken=" + ShareToken, Summary)]
    public async Task Read_OverHttpWithoutALogin_ChecksTheShareTokenFromTheAddress(string path, string operation)
    {
        using var host = await StartHostAsync();

        var response = await host.GetTestClient().SendAsync(ApiTestHost.Get($"/api/trips/{TripId}/{path}"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            new object[]
            {
                new TripAccessRequest(TripId, null, ShareToken, TripAccessKind.Read),
                new ServiceCall(operation, TripId),
            },
            _log.Calls);
    }

    [Fact]
    public async Task Read_OverHttpWithALogin_ChecksTheSignedInUser()
    {
        using var host = await StartHostAsync();

        var response = await host.GetTestClient().SendAsync(ApiTestHost.Get($"/api/trips/{TripId}/track", UserId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new TripAccessRequest(TripId, UserId, null, TripAccessKind.Read), _log.Calls[0]);
    }

    private Task<Microsoft.Extensions.Hosting.IHost> StartHostAsync() =>
        ApiTestHost.StartAsync(services =>
        {
            services.AddSingleton<ITripAccess>(_access);
            services.AddSingleton<ITrackingService>(_tracking);
        });

    // Reads are given the share token; the writing actions take none.
    private async Task<IResult> RunAsync(string operation) =>
        operation switch
        {
            Upload => await _controller.UploadPoints(TripId, Batch, Token),
            FullRoute => await _controller.GetRoute(TripId, ShareToken, false, Token),
            SimplifiedRoute => await _controller.GetRoute(TripId, ShareToken, true, Token),
            Summary => await _controller.GetSummary(TripId, ShareToken, Token),
            Finish => await _controller.Finish(TripId, Token),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

    private sealed class FakeTracking : ITrackingService
    {
        public const double FullLatitude = 49.1;
        public const double SimplifiedLatitude = 49.2;

        private readonly CallLog _log;

        public FakeTracking(CallLog log)
        {
            _log = log;
        }

        public Error? Failure { get; set; }

        public Task<Result<TrackUploadResultDto, Error>> UploadPointsAsync(
            Guid tripId,
            UploadTrackPointsRequest request,
            CancellationToken ct) =>
            Answer(new ServiceCall(Upload, tripId, Argument: request), new TrackUploadResultDto(1, 1, 0, []), ct);

        public Task<Result<IReadOnlyList<TrackPointDto>, Error>> GetRouteAsync(Guid tripId, CancellationToken ct) =>
            Answer(new ServiceCall(FullRoute, tripId), Route(FullLatitude), ct);

        public Task<Result<IReadOnlyList<TrackPointDto>, Error>> GetSimplifiedRouteAsync(
            Guid tripId,
            CancellationToken ct) =>
            Answer(new ServiceCall(SimplifiedRoute, tripId), Route(SimplifiedLatitude), ct);

        public Task<Result<TrackSummaryDto, Error>> GetSummaryAsync(Guid tripId, CancellationToken ct) =>
            Answer(new ServiceCall(Summary, tripId), new TrackSummaryDto(1.5, 2, null, null, 60), ct);

        public Task<UnitResult<Error>> FinishRecordingAsync(Guid tripId, CancellationToken ct)
        {
            _log.Add(new ServiceCall(Finish, tripId), ct);
            return Task.FromResult(Failure is { } error ? UnitResult.Failure(error) : UnitResult.Success<Error>());
        }

        private static IReadOnlyList<TrackPointDto> Route(double latitude) =>
            [new TrackPointDto(Guid.NewGuid(), latitude, 24.03, null, null, DateTimeOffset.UnixEpoch)];

        private Task<Result<T, Error>> Answer<T>(ServiceCall call, T value, CancellationToken ct)
        {
            _log.Add(call, ct);
            return Task.FromResult(Failure is { } error
                ? Result.Failure<T, Error>(error)
                : Result.Success<T, Error>(value));
        }
    }
}
