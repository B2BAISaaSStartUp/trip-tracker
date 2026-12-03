using TripTracker.Identity.Domain;

namespace TripTracker.Identity.Persistence;

/// <summary>What decides whether a token issued to an account is still good.</summary>
internal sealed record AccountStanding(string Role, bool IsBlocked, string? SecurityStamp);

/// <summary>Reads of stored accounts that <c>UserManager</c> does not offer: both go past what is already loaded.</summary>
internal interface IAccountStore
{
    /// <summary>
    /// Reads the stored role, blocked state and security stamp, or <c>null</c> when there is no such account. Nothing is kept
    /// loaded, so later work in the same request reads the account itself.
    /// </summary>
    Task<AccountStanding?> FindStandingAsync(Guid userId, CancellationToken ct);

    /// <summary>
    /// Replaces the values of an account loaded earlier with the stored ones and drops its unsaved changes.
    /// Returns <c>false</c> when the account no longer exists.
    /// </summary>
    Task<bool> ReloadAsync(AppUser user, CancellationToken ct);
}
