using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TripTracker.Identity.Contracts;
using TripTracker.Identity.Domain;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Core.Validation;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Identity.Application;

internal sealed class DisplayNameService : IDisplayNameService
{
    private readonly UserManager<AppUser> _users;
    private readonly ICurrentUser _currentUser;

    public DisplayNameService(UserManager<AppUser> users, ICurrentUser currentUser)
    {
        _users = users;
        _currentUser = currentUser;
    }

    public async Task<Result<UserDto, Error>> ChangeOwnAsync(string displayName, CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return IdentityErrors.NotAuthenticated();
        }

        var validation = new DisplayNameChangeValidator().Validate(new DisplayNameChange(displayName));
        if (!validation.IsValid)
        {
            return validation.ToList().First();
        }

        var user = await _users.FindByIdAsync(_currentUser.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound();
        }

        // An unchanged name is not written: the write would only collide with other writes to the account.
        var name = displayName.Trim();
        if (user.DisplayName == name)
        {
            return user.ToDto();
        }

        user.Rename(name);
        var updated = await _users.UpdateAsync(user);
        if (updated.Succeeded)
        {
            return user.ToDto();
        }

        if (updated.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure)))
        {
            return await ResolveCollisionAsync(user.Id, name, ct);
        }

        return IdentityErrors.FromIdentityResult(updated);
    }

    private static Error ChangedConcurrently() =>
        Error.Conflict("auth.user.changed.concurrently", "The account was changed at the same time; try again");

    /// <summary>
    /// Another request wrote the account first. When it stored the requested name, as a repeated request does, the
    /// names do not compete and the rename has happened. Otherwise the caller is told about the conflict.
    /// </summary>
    private async Task<Result<UserDto, Error>> ResolveCollisionAsync(Guid userId, string name, CancellationToken ct)
    {
        // Without tracking, because the tracked copy still holds the values that could not be saved.
        var stored = await _users.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, ct);
        if (stored is null)
        {
            return IdentityErrors.UserNotFound();
        }

        return stored.DisplayName == name ? stored.ToDto() : ChangedConcurrently();
    }
}
