using CSharpFunctionalExtensions;
using TripTracker.Api.Adapters;
using TripTracker.Identity.Contracts;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Api.Tests.Adapters;

public class IdentityProfileAccountTests
{
    private readonly FakeIdentity _identity = new();
    private readonly IdentityProfileAccount _account;

    public IdentityProfileAccountTests()
    {
        _account = new IdentityProfileAccount(_identity, _identity);
    }

    private static UserDto User(string name) =>
        new(Guid.NewGuid(), "ann@example.com", name, "User", false, DateTimeOffset.UnixEpoch);

    [Fact]
    public async Task GetDisplayName_ReturnsTheNameOfTheSignedInAccount()
    {
        _identity.CurrentUser = User("Ann");

        var result = await _account.GetDisplayNameAsync(CancellationToken.None);

        Assert.Equal("Ann", result.Value);
    }

    [Fact]
    public async Task GetDisplayName_PassesTheErrorOn()
    {
        var error = Error.NotFound("auth.user.not.found", "User was not found");
        _identity.CurrentUser = error;

        var result = await _account.GetDisplayNameAsync(CancellationToken.None);

        Assert.Equal(error, result.Error);
    }

    [Fact]
    public async Task ChangeDisplayName_SendsTheNameToIdentity_AndReturnsTheSavedOne()
    {
        _identity.Renamed = User("Anna");

        var result = await _account.ChangeDisplayNameAsync("  Anna  ", CancellationToken.None);

        Assert.Equal(["  Anna  "], _identity.RenameCalls);
        Assert.Equal("Anna", result.Value);
    }

    [Fact]
    public async Task ChangeDisplayName_PassesTheErrorOn()
    {
        var error = Error.Validation("value.too.long", "DisplayName must not exceed 100 characters", "DisplayName");
        _identity.Renamed = error;

        var result = await _account.ChangeDisplayNameAsync("Anna", CancellationToken.None);

        Assert.Equal(error, result.Error);
    }

    /// <summary>Only the two operations the adapter uses are available.</summary>
    private sealed class FakeIdentity : IAuthService, IDisplayNameService
    {
        public Result<UserDto, Error> CurrentUser { get; set; }

        public Result<UserDto, Error> Renamed { get; set; }

        public List<string> RenameCalls { get; } = [];

        public Task<Result<UserDto, Error>> GetCurrentUserAsync(CancellationToken ct) => Task.FromResult(CurrentUser);

        public Task<Result<UserDto, Error>> ChangeOwnAsync(string displayName, CancellationToken ct)
        {
            RenameCalls.Add(displayName);
            return Task.FromResult(Renamed);
        }

        public Task<Result<AuthResponse, Error>> RegisterAsync(RegisterRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<AuthResponse, Error>> LoginAsync(LoginRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<AuthResponse, Error>> LoginWithGoogleAsync(GoogleLoginRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<AuthResponse, Error>> RefreshAsync(RefreshRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<UnitResult<Error>> LogoutAsync(RefreshRequest request, CancellationToken ct) =>
            throw new NotSupportedException();
    }
}
