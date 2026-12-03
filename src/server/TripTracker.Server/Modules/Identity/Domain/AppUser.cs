using Microsoft.AspNetCore.Identity;
using TripTracker.SharedKernel.TripTracker.Framework;

namespace TripTracker.Identity.Domain;

/// <summary>An account. The role is stored as a plain string (<see cref="RoleNames"/>), so no role tables are needed.</summary>
internal sealed class AppUser : IdentityUser<Guid>
{
    /// <summary>Longest display name accepted.</summary>
    public const int DisplayNameMaxLength = 100;

    /// <summary>Longest role string stored.</summary>
    public const int RoleMaxLength = 16;

    public string DisplayName { get; private set; } = string.Empty;

    /// <summary>One of <see cref="RoleNames.USER"/> and <see cref="RoleNames.ADMIN"/>.</summary>
    public string Role { get; private set; } = RoleNames.USER;

    /// <summary>Set by an administrator; a blocked account cannot sign in.</summary>
    public bool IsBlocked { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Creates an account whose user name is its e-mail.</summary>
    public static AppUser Create(
        string email,
        string displayName,
        string role,
        DateTimeOffset now,
        bool emailConfirmed = false) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = emailConfirmed,
            DisplayName = displayName,
            Role = role,
            CreatedAt = now,
        };

    public void Rename(string displayName) => DisplayName = displayName;

    /// <summary>
    /// Blocks the account and changes its security stamp in the same write, which ends every access token issued
    /// until now: they carry the old stamp.
    /// </summary>
    public void Block()
    {
        IsBlocked = true;
        SecurityStamp = NewStamp();
    }

    /// <summary>
    /// Unblocks the account. The stamp changes again, so that a token issued while the block was being set (by a
    /// sign-in that overlapped it) cannot come back to life either.
    /// </summary>
    public void Unblock()
    {
        IsBlocked = false;
        SecurityStamp = NewStamp();
    }

    private static string NewStamp() => Guid.NewGuid().ToString("N");
}
