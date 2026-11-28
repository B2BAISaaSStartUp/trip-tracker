using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Identity.Contracts;

/// <summary>Lets the signed-in user change their own display name (FR-05).</summary>
public interface IDisplayNameService
{
    /// <summary>
    /// Renames the signed-in account and returns it. The name follows the same rules as at registration and, in
    /// addition, must not contain control characters (including line breaks and tabs).
    /// An unchanged name is not written. Fails with Conflict when the account was changed at the same time, unless it
    /// now has the requested name.
    /// An access token that was already issued keeps the old name until a new one is issued by a sign-in or a refresh.
    /// </summary>
    Task<Result<UserDto, Error>> ChangeOwnAsync(string displayName, CancellationToken ct);
}
