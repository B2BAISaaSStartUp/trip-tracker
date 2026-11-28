using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Identity;
using TripTracker.Identity.Contracts;
using TripTracker.Identity.Domain;
using TripTracker.Identity.Persistence;
using TripTracker.SharedKernel.TripTracker.Framework;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Identity.Application;

internal sealed class UserManagementService : IUserManagement
{
    /// <summary>
    /// How often a block or unblock is tried while other requests keep writing the account. Without retries, a user
    /// who happens to be renaming themselves would make their own block fail. The limit is generous because an
    /// attempt is cheap, and a user who renames without pause makes many attempts in a row collide.
    /// </summary>
    internal const int MaxAttempts = 50;

    private readonly UserManager<AppUser> _users;
    private readonly IAccountStore _accounts;
    private readonly IRefreshTokenStore _refreshTokens;
    private readonly TimeProvider _clock;

    public UserManagementService(
        UserManager<AppUser> users,
        IAccountStore accounts,
        IRefreshTokenStore refreshTokens,
        TimeProvider clock)
    {
        _users = users;
        _accounts = accounts;
        _refreshTokens = refreshTokens;
        _clock = clock;
    }

    public async Task<Result<UserDto, Error>> GetByIdAsync(Guid userId, CancellationToken ct)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound();
        }

        return user.ToDto();
    }

    public async Task<UnitResult<Error>> BlockAsync(Guid userId, CancellationToken ct)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound();
        }

        var blocked = await SetBlockedAsync(user, blocked: true, ct);
        if (blocked.IsFailure)
        {
            return blocked;
        }

        await _refreshTokens.RevokeAllForUserAsync(userId, _clock.GetUtcNow(), ct);
        return UnitResult.Success<Error>();
    }

    public async Task<UnitResult<Error>> UnblockAsync(Guid userId, CancellationToken ct)
    {
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound();
        }

        // An active account keeps its sessions: there is nothing to undo.
        if (!user.IsBlocked)
        {
            return UnitResult.Success<Error>();
        }

        // Old sessions end before the account works again. A sign-in that overlapped the block can leave a refresh
        // token behind, which must not come back to life.
        await _refreshTokens.RevokeAllForUserAsync(userId, _clock.GetUtcNow(), ct);
        return await SetBlockedAsync(user, blocked: false, ct);
    }

    private async Task<UnitResult<Error>> SetBlockedAsync(AppUser user, bool blocked, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            // Checked on every attempt, because each one looks at freshly stored values.
            if (blocked && user.Role == RoleNames.ADMIN)
            {
                return IdentityErrors.AdminCannotBeBlocked();
            }

            if (user.IsBlocked == blocked)
            {
                return UnitResult.Success<Error>();
            }

            if (blocked)
            {
                user.Block();
            }
            else
            {
                user.Unblock();
            }

            var updated = await _users.UpdateAsync(user);
            if (updated.Succeeded)
            {
                return UnitResult.Success<Error>();
            }

            if (!IdentityErrors.IsConcurrencyFailure(updated))
            {
                return IdentityErrors.FromIdentityResult(updated);
            }

            // Another request wrote the account first. Start again from what it stored, so none of it is undone.
            if (!await _accounts.ReloadAsync(user, ct))
            {
                return IdentityErrors.UserNotFound();
            }
        }

        // The last reload may show that another request already did what was asked.
        return user.IsBlocked == blocked
            ? UnitResult.Success<Error>()
            : IdentityErrors.ChangedConcurrently();
    }
}
