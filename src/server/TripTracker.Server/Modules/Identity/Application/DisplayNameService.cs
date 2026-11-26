using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Identity;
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

        user.Rename(displayName.Trim());
        var updated = await _users.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            return IdentityErrors.FromIdentityResult(updated);
        }

        return user.ToDto();
    }
}
