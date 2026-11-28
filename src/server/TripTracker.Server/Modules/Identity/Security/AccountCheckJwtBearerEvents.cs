using Microsoft.AspNetCore.Authentication.JwtBearer;
using TripTracker.Identity.Persistence;

namespace TripTracker.Identity.Security;

/// <summary>
/// Checks the account behind every correctly signed token, on every request. A token stops working as soon as its
/// account is blocked or deleted, or no longer has the role the token claims.
/// <para>
/// A rejected token only means that the caller is not signed in: an endpoint that requires sign-in answers 401,
/// and an anonymous endpoint treats the caller as a guest.
/// </para>
/// </summary>
internal sealed class AccountCheckJwtBearerEvents : JwtBearerEvents
{
    // Seen in server logs only. The 401 response does not say why a token was refused.
    private const string Rejected = "The token's account is missing, blocked or has another role.";

    private readonly IAccountStore _accounts;

    public AccountCheckJwtBearerEvents(IAccountStore accounts)
    {
        _accounts = accounts;
    }

    public override async Task TokenValidated(TokenValidatedContext context)
    {
        var subject = context.Principal?.FindFirst("sub")?.Value;
        var role = context.Principal?.FindFirst("role")?.Value;

        if (!Guid.TryParse(subject, out var userId))
        {
            context.Fail(Rejected);
            return;
        }

        var account = await _accounts.FindStandingAsync(userId, context.HttpContext.RequestAborted);
        if (account is null || account.IsBlocked || account.Role != role)
        {
            context.Fail(Rejected);
        }
    }
}
