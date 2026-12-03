using Microsoft.AspNetCore.Identity;
using TripTracker.Identity.Domain;

namespace TripTracker.Identity.Security;

/// <summary>
/// Requires at least one letter of any case and script. ASP.NET Core Identity can require a lowercase or an
/// uppercase letter, but not "either", so this rule is added next to the built-in ones (length and digit).
/// </summary>
internal sealed class LetterPasswordValidator : IPasswordValidator<AppUser>
{
    // The code starts with "Password", so IdentityErrors reports it as auth.password.weak, like the built-in rules.
    internal const string ErrorCode = "PasswordRequiresLetter";

    public Task<IdentityResult> ValidateAsync(UserManager<AppUser> manager, AppUser user, string? password)
    {
        if (!string.IsNullOrEmpty(password) && password.Any(char.IsLetter))
        {
            return Task.FromResult(IdentityResult.Success);
        }

        return Task.FromResult(IdentityResult.Failed(new IdentityError
        {
            Code = ErrorCode,
            Description = "Passwords must have at least one letter.",
        }));
    }
}
