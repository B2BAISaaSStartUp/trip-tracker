namespace TripTracker.Identity.Security;

/// <summary>Names of the claims of an access token that are not part of the standard set.</summary>
internal static class TokenClaims
{
    /// <summary>
    /// The account's security stamp at the moment the token was issued. The stamp changes when the account is
    /// blocked or unblocked, so a token issued before a block stays dead after the account works again.
    /// </summary>
    public const string SecurityStamp = "stamp";
}
