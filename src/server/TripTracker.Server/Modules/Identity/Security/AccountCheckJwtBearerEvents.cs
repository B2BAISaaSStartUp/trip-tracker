using Microsoft.AspNetCore.Authentication.JwtBearer;
using TripTracker.Identity.Persistence;

namespace TripTracker.Identity.Security;

/// <summary>
/// Checks the account behind every correctly signed token, on every request. A token stops working as soon as its
/// account is blocked or deleted, no longer has the role the token claims, or has had its security stamp changed
/// since the token was issued (which a block and an unblock do), so it does not work again after an unblock.
/// <para>
/// A rejected token only means that the caller is not signed in: an endpoint that requires sign-in answers 401,
/// and an anonymous endpoint treats the caller as a guest.
/// </para>
/// </summary>
internal sealed class AccountCheckJwtBearerEvents : JwtBearerEvents
{
    // Seen in server logs only. The 401 response does not say why a token was refused.
    private const string Rejected = "The token's account is missing, blocked, has another role or changed after the token was issued.";

    private readonly IAccountStore _accounts;

    public AccountCheckJwtBearerEvents(IAccountStore accounts)
    {
        _accounts = accounts;
    }

    public override Task Challenge(JwtBearerChallengeContext context)
    {
        // The handler's description is text from the validation exception (expiry time, expected issuer or audience).
        // The header keeps error="invalid_token", which is all a client needs; the reason is in the server log.
        context.ErrorDescription = null;
        return base.Challenge(context);
    }

    public override async Task TokenValidated(TokenValidatedContext context)
    {
        var subject = context.Principal?.FindFirst("sub")?.Value;
        var role = context.Principal?.FindFirst("role")?.Value;

        // A token without the claim was issued before stamps existed: it is refused, and the client refreshes it.
        var stamp = context.Principal?.FindFirst(TokenClaims.SecurityStamp)?.Value;

        if (!Guid.TryParse(subject, out var userId))
        {
            context.Fail(Rejected);
            return;
        }

        var account = await _accounts.FindStandingAsync(userId, context.HttpContext.RequestAborted);
        if (account is null
            || account.IsBlocked
            || account.Role != role
            || !string.Equals(account.SecurityStamp ?? string.Empty, stamp, StringComparison.Ordinal))
        {
            context.Fail(Rejected);
        }
    }
}
