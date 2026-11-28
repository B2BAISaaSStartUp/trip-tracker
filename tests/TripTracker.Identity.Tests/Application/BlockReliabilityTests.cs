using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using TripTracker.Identity.Application;
using TripTracker.Identity.Contracts;
using TripTracker.Identity.Domain;
using TripTracker.Identity.Persistence;
using TripTracker.Identity.Tests.Fakes;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Identity.Tests.Application;

/// <summary>
/// Block and unblock while other requests write the same account, and what happens to sessions. The test's own scope
/// reads the account first, so that whatever it writes next is based on values another request has since replaced.
/// </summary>
public class BlockReliabilityTests : IDisposable
{
    private readonly IdentityTestBed _bed = new();

    public void Dispose() => _bed.Dispose();

    private async Task<AuthResponse> Account()
    {
        var account = (await _bed.RegisterAsync()).Value;
        _bed.User.SignInAs(account.User.Id);
        return account;
    }

    private Task<AppUser?> ReadHere(Guid userId) => _bed.Manager.FindByIdAsync(userId.ToString());

    private async Task InAnotherRequest(Func<IServiceProvider, Task> request)
    {
        using var scope = _bed.Scopes.CreateScope();
        await request(scope.ServiceProvider);
    }

    private Task RenameInAnotherRequest(string name) =>
        InAnotherRequest(async request => Assert.True(
            (await request.GetRequiredService<IDisplayNameService>().ChangeOwnAsync(name, CancellationToken.None))
                .IsSuccess));

    /// <summary>Reads the account as a new request would.</summary>
    private async Task<AppUser?> Stored(Guid userId)
    {
        using var scope = _bed.Scopes.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>().FindByIdAsync(userId.ToString());
    }

    private Task<Result<AuthResponse, Error>> Refresh(string token) =>
        _bed.Auth.RefreshAsync(new RefreshRequest(token), CancellationToken.None);

    [Fact]
    public async Task Block_AfterAnotherRequestRenamedTheAccount_StillBlocks_AndKeepsTheNewName()
    {
        var id = (await Account()).User.Id;
        await ReadHere(id);
        await RenameInAnotherRequest("Renamed meanwhile");

        var result = await _bed.Users.BlockAsync(id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var stored = (await Stored(id))!;
        Assert.True(stored.IsBlocked);
        Assert.Equal("Renamed meanwhile", stored.DisplayName);
    }

    [Fact]
    public async Task Unblock_AfterAnotherWriteFirst_StillUnblocks()
    {
        var id = (await Account()).User.Id;
        await _bed.Users.BlockAsync(id, CancellationToken.None);
        await ReadHere(id);
        await RenameInAnotherRequest("Renamed meanwhile");

        var result = await _bed.Users.UnblockAsync(id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var stored = (await Stored(id))!;
        Assert.False(stored.IsBlocked);
        Assert.Equal("Renamed meanwhile", stored.DisplayName);
    }

    [Fact]
    public async Task Block_WhenAnotherRequestBlockedFirst_Succeeds()
    {
        var id = (await Account()).User.Id;
        await ReadHere(id);
        await InAnotherRequest(request =>
            request.GetRequiredService<IUserManagement>().BlockAsync(id, CancellationToken.None));

        var result = await _bed.Users.BlockAsync(id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True((await Stored(id))!.IsBlocked);
    }

    [Fact]
    public async Task Block_WhenTheAccountWasDeletedMeanwhile_IsNotFound()
    {
        var id = (await Account()).User.Id;
        await ReadHere(id);
        await InAnotherRequest(async request =>
        {
            var users = request.GetRequiredService<UserManager<AppUser>>();
            Assert.True((await users.DeleteAsync((await users.FindByIdAsync(id.ToString()))!)).Succeeded);
        });

        var result = await _bed.Users.BlockAsync(id, CancellationToken.None);

        ErrorAssert.Fails(result, ErrorType.NOT_FOUND, "auth.user.not.found");
    }

    [Fact]
    public async Task Block_WhileTheAccountKeepsChanging_GivesUpWithAConflict()
    {
        var id = (await Account()).User.Id;
        var relentless = new WritesAfterEveryReload(
            _bed.Accounts,
            attempt => RenameInAnotherRequest($"Name {attempt}"));
        var service = new UserManagementService(_bed.Manager, relentless, _bed.RefreshTokens, _bed.Clock);
        await ReadHere(id);
        await RenameInAnotherRequest("First change");

        var result = await service.BlockAsync(id, CancellationToken.None);

        ErrorAssert.Fails(result, ErrorType.CONFLICT, "auth.user.changed.concurrently");
        Assert.Equal(UserManagementService.MaxAttempts, relentless.Reloads);
        Assert.False((await Stored(id))!.IsBlocked);
    }

    [Fact]
    public async Task Unblock_EndsASessionLeftBehindByASignInThatOverlappedTheBlock()
    {
        var account = await Account();
        await _bed.Users.BlockAsync(account.User.Id, CancellationToken.None);

        // What such a sign-in leaves: a refresh token stored after the block had already ended all sessions.
        var leftBehind = _bed.Tokens.CreateRefreshToken();
        await _bed.RefreshTokens.AddAsync(
            RefreshToken.Create(account.User.Id, leftBehind.Hash, _bed.Clock.GetUtcNow(), leftBehind.ExpiresAt),
            CancellationToken.None);

        await _bed.Users.UnblockAsync(account.User.Id, CancellationToken.None);

        ErrorAssert.Fails(await Refresh(leftBehind.Raw), ErrorType.UNAUTHORIZED, "auth.refresh.invalid");
    }

    [Fact]
    public async Task Unblock_EndsSessionsWhileTheAccountIsStillBlocked()
    {
        var id = (await Account()).User.Id;
        await _bed.Users.BlockAsync(id, CancellationToken.None);
        bool? blockedWhenSessionsEnded = null;
        var observed = new ObservedRefreshTokens(
            _bed.RefreshTokens,
            async () => blockedWhenSessionsEnded = (await Stored(id))!.IsBlocked);
        var service = new UserManagementService(_bed.Manager, _bed.Accounts, observed, _bed.Clock);

        await service.UnblockAsync(id, CancellationToken.None);

        Assert.True(blockedWhenSessionsEnded);
        Assert.False((await Stored(id))!.IsBlocked);
    }

    [Fact]
    public async Task Unblock_OfAnActiveAccount_KeepsItsSessions()
    {
        var account = await Account();

        await _bed.Users.UnblockAsync(account.User.Id, CancellationToken.None);

        Assert.True((await Refresh(account.RefreshToken)).IsSuccess);
    }

    [Fact]
    public async Task Unblock_AfterABlock_DoesNotBringTheOldSessionBack()
    {
        var account = await Account();
        await _bed.Users.BlockAsync(account.User.Id, CancellationToken.None);

        await _bed.Users.UnblockAsync(account.User.Id, CancellationToken.None);

        ErrorAssert.Fails(await Refresh(account.RefreshToken), ErrorType.UNAUTHORIZED);
        var login = await _bed.Auth.LoginAsync(
            new LoginRequest(IdentityTestBed.Email, IdentityTestBed.Password),
            CancellationToken.None);
        Assert.True(login.IsSuccess);
    }

    /// <summary>Another request writes the account again right after each reload, so the next attempt collides too.</summary>
    private sealed class WritesAfterEveryReload : IAccountStore
    {
        private readonly IAccountStore _inner;
        private readonly Func<int, Task> _write;

        public WritesAfterEveryReload(IAccountStore inner, Func<int, Task> write)
        {
            _inner = inner;
            _write = write;
        }

        public int Reloads { get; private set; }

        public Task<AccountStanding?> FindStandingAsync(Guid userId, CancellationToken ct) =>
            _inner.FindStandingAsync(userId, ct);

        public async Task<bool> ReloadAsync(AppUser user, CancellationToken ct)
        {
            var exists = await _inner.ReloadAsync(user, ct);
            Reloads++;
            await _write(Reloads);
            return exists;
        }
    }

    private sealed class ObservedRefreshTokens : IRefreshTokenStore
    {
        private readonly IRefreshTokenStore _inner;
        private readonly Func<Task> _beforeRevokingAll;

        public ObservedRefreshTokens(IRefreshTokenStore inner, Func<Task> beforeRevokingAll)
        {
            _inner = inner;
            _beforeRevokingAll = beforeRevokingAll;
        }

        public Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken ct) =>
            _inner.FindByHashAsync(tokenHash, ct);

        public Task AddAsync(RefreshToken token, CancellationToken ct) => _inner.AddAsync(token, ct);

        public Task SaveAsync(CancellationToken ct) => _inner.SaveAsync(ct);

        public async Task RevokeAllForUserAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
        {
            await _beforeRevokingAll();
            await _inner.RevokeAllForUserAsync(userId, now, ct);
        }
    }
}
