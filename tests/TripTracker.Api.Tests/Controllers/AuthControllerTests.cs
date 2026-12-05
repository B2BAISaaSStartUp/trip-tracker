using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Http;
using TripTracker.Api.Controllers;
using TripTracker.Api.Tests.Support;
using TripTracker.Identity.Contracts;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace TripTracker.Api.Tests.Controllers;

/// <summary>
/// The auth controller only maps HTTP to <see cref="IAuthService"/>. Which actions need a login is pinned by
/// <see cref="EndpointAuthorizationTests"/>.
/// </summary>
public class AuthControllerTests : IDisposable
{
    private const string Register = "Register";
    private const string Login = "Login";
    private const string Google = "Google";
    private const string Refresh = "Refresh";
    private const string Logout = "Logout";
    private const string Me = "Me";

    private static readonly RegisterRequest NewAccount = new("ann@example.test", "PASSWORD1", "Ann");
    private static readonly LoginRequest Credentials = new("ann@example.test", "PASSWORD1");
    private static readonly GoogleLoginRequest GoogleToken = new("google-id-token");
    private static readonly RefreshRequest ToRefresh = new("refresh-token");
    private static readonly RefreshRequest ToRevoke = new("token-to-revoke");

    private static readonly UserDto Ann = new(
        Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"),
        "ann@example.test",
        "Ann",
        "User",
        false,
        DateTimeOffset.UnixEpoch);

    private readonly CallLog _log = new();
    private readonly FakeAuthService _auth;
    private readonly ControllerExchange _exchange = new();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly AuthController _controller;

    public AuthControllerTests()
    {
        _auth = new FakeAuthService(_log);
        _controller = _exchange.Attach(new AuthController(_auth));
    }

    private CancellationToken Token => _cancellation.Token;

    public void Dispose()
    {
        _exchange.Dispose();
        _cancellation.Dispose();
    }

    [Theory]
    [InlineData(Register)]
    [InlineData(Login)]
    [InlineData(Google)]
    [InlineData(Refresh)]
    [InlineData(Logout)]
    [InlineData(Me)]
    public async Task Action_HandsItsRequestToTheService(string operation)
    {
        await RunAsync(operation);

        object? request = operation switch
        {
            Register => NewAccount,
            Login => Credentials,
            Google => GoogleToken,
            Refresh => ToRefresh,
            Logout => ToRevoke,
            _ => null,
        };
        Assert.Equal(new object[] { new AuthCall(operation, request) }, _log.Calls);
        Assert.Equal(Token, Assert.Single(_log.Tokens));
    }

    [Fact]
    public async Task Register_WhenTheAccountIsCreated_Answers201PointingAtTheAccount()
    {
        var answer = await _exchange.ExecuteAsync(await RunAsync(Register));

        Assert.Equal(StatusCodes.Status201Created, answer.Status);
        Assert.Equal("/api/auth/me", answer.Headers.Location);
        Assert.Equal("access-token", answer.Result.GetProperty("accessToken").GetString());
        Assert.Equal(Ann.Id, answer.Result.GetProperty("user").GetProperty("id").GetGuid());
    }

    [Theory]
    [InlineData(Login)]
    [InlineData(Google)]
    [InlineData(Refresh)]
    public async Task SignIn_WhenItSucceeds_Answers200WithTheTokens(string operation)
    {
        var answer = await _exchange.ExecuteAsync(await RunAsync(operation));

        Assert.Equal(StatusCodes.Status200OK, answer.Status);
        Assert.False(answer.Headers.ContainsKey("Location"));
        Assert.Equal("access-token", answer.Result.GetProperty("accessToken").GetString());
        Assert.Equal("next-refresh-token", answer.Result.GetProperty("refreshToken").GetString());
        Assert.Equal(Ann.Email, answer.Result.GetProperty("user").GetProperty("email").GetString());
    }

    [Fact]
    public async Task Logout_WhenTheTokenIsRevoked_Answers204WithoutABody()
    {
        var answer = await _exchange.ExecuteAsync(await RunAsync(Logout));

        Assert.Equal(StatusCodes.Status204NoContent, answer.Status);
        Assert.Empty(answer.Bytes);
    }

    [Fact]
    public async Task Me_ReturnsTheAccountWithoutAnythingSecret()
    {
        var answer = await _exchange.ExecuteAsync(await RunAsync(Me));

        Assert.Equal(StatusCodes.Status200OK, answer.Status);
        Assert.Equal(
            ["createdAt", "displayName", "email", "id", "isBlocked", "role"],
            answer.Result.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(Ann.Id, answer.Result.GetProperty("id").GetGuid());
    }

    // The codes are those of the Identity module. Logout is meant to succeed always; a failure is still passed on.
    [Theory]
    [InlineData(Register, ErrorType.ALREADY_EXISTS, "auth.email.taken", 409)]
    [InlineData(Register, ErrorType.VALIDATION, "auth.password.weak", 400)]
    [InlineData(Login, ErrorType.UNAUTHORIZED, "auth.credentials.invalid", 401)]
    [InlineData(Login, ErrorType.FORBIDDEN, "auth.account.blocked", 403)]
    [InlineData(Login, ErrorType.TOO_MANY_REQUESTS, "auth.account.locked", 429)]
    [InlineData(Google, ErrorType.UNAUTHORIZED, "auth.google.invalid", 401)]
    [InlineData(Google, ErrorType.UNAUTHORIZED, "auth.google.not.configured", 401)]
    [InlineData(Refresh, ErrorType.UNAUTHORIZED, "auth.refresh.invalid", 401)]
    [InlineData(Refresh, ErrorType.FORBIDDEN, "auth.account.blocked", 403)]
    [InlineData(Logout, ErrorType.FAILURE, "auth.operation.failed", 500)]
    [InlineData(Me, ErrorType.UNAUTHORIZED, "auth.user.not.authenticated", 401)]
    [InlineData(Me, ErrorType.NOT_FOUND, "auth.user.not.found", 404)]
    public async Task Action_WhenTheServiceRefuses_AnswersWithItsError(
        string operation,
        ErrorType type,
        string code,
        int expected)
    {
        _auth.Failure = AuthError(type, code);

        var answer = await _exchange.ExecuteAsync(await RunAsync(operation));

        Assert.Equal(expected, answer.Status);
        Assert.Equal(code, answer.ErrorCode);
        Assert.False(answer.Headers.ContainsKey("Location"));
    }

    private static Error AuthError(ErrorType type, string code) =>
        type switch
        {
            ErrorType.VALIDATION => Error.Validation(code, "Message"),
            ErrorType.NOT_FOUND => Error.NotFound(code, "Message"),
            ErrorType.ALREADY_EXISTS => Error.AlreadyExist(code, "Message"),
            ErrorType.UNAUTHORIZED => Error.Unauthorized(code, "Message"),
            ErrorType.FORBIDDEN => Error.Forbidden(code, "Message"),
            ErrorType.TOO_MANY_REQUESTS => Error.TooManyRequests(code, "Message"),
            ErrorType.FAILURE => Error.Failure(code, "Message"),
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };

    private async Task<IResult> RunAsync(string operation) =>
        operation switch
        {
            Register => await _controller.Register(NewAccount, Token),
            Login => await _controller.Login(Credentials, Token),
            Google => await _controller.Google(GoogleToken, Token),
            Refresh => await _controller.Refresh(ToRefresh, Token),
            Logout => await _controller.Logout(ToRevoke, Token),
            Me => await _controller.Me(Token),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

    private sealed record AuthCall(string Operation, object? Request);

    private sealed class FakeAuthService : IAuthService
    {
        private static readonly AuthResponse Tokens = new(
            "access-token",
            DateTimeOffset.UnixEpoch.AddHours(1),
            "next-refresh-token",
            DateTimeOffset.UnixEpoch.AddDays(14),
            Ann);

        private readonly CallLog _log;

        public FakeAuthService(CallLog log)
        {
            _log = log;
        }

        public Error? Failure { get; set; }

        public Task<Result<AuthResponse, Error>> RegisterAsync(RegisterRequest request, CancellationToken ct) =>
            Answer(new AuthCall(AuthControllerTests.Register, request), Tokens, ct);

        public Task<Result<AuthResponse, Error>> LoginAsync(LoginRequest request, CancellationToken ct) =>
            Answer(new AuthCall(AuthControllerTests.Login, request), Tokens, ct);

        public Task<Result<AuthResponse, Error>> LoginWithGoogleAsync(
            GoogleLoginRequest request,
            CancellationToken ct) =>
            Answer(new AuthCall(AuthControllerTests.Google, request), Tokens, ct);

        public Task<Result<AuthResponse, Error>> RefreshAsync(RefreshRequest request, CancellationToken ct) =>
            Answer(new AuthCall(AuthControllerTests.Refresh, request), Tokens, ct);

        public Task<UnitResult<Error>> LogoutAsync(RefreshRequest request, CancellationToken ct)
        {
            _log.Add(new AuthCall(AuthControllerTests.Logout, request), ct);
            return Task.FromResult(Failure is { } error ? UnitResult.Failure(error) : UnitResult.Success<Error>());
        }

        public Task<Result<UserDto, Error>> GetCurrentUserAsync(CancellationToken ct) =>
            Answer(new AuthCall(AuthControllerTests.Me, null), Ann, ct);

        private Task<Result<T, Error>> Answer<T>(AuthCall call, T value, CancellationToken ct)
        {
            _log.Add(call, ct);
            return Task.FromResult(Failure is { } error
                ? Result.Failure<T, Error>(error)
                : Result.Success<T, Error>(value));
        }
    }
}
