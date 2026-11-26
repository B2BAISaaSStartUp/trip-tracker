using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Identity.Contracts;

/// <summary>Lets the signed-in user change their own display name (FR-05).</summary>
public interface IDisplayNameService
{
    /// <summary>
    /// Renames the signed-in account and returns it. The name follows the same rules as at registration.
    /// An access token that was already issued keeps the old name until a new one is issued by a sign-in or a refresh.
    /// </summary>
    Task<Result<UserDto, Error>> ChangeOwnAsync(string displayName, CancellationToken ct);
}
