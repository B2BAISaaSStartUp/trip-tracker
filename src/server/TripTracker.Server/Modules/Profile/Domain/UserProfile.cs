using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Domain;

/// <summary>
/// What Profile itself stores about a user, apart from the avatar, which is a separate entity so that reading a
/// profile does not load the image. The name belongs to the account. Always created through <see cref="Create"/>.
/// </summary>
internal sealed class UserProfile
{
    /// <summary>Longest bio accepted.</summary>
    public const int BioMaxLength = 500;

    // Required by EF Core.
    private UserProfile()
    {
    }

    private UserProfile(Guid userId, string? bio, DateTimeOffset now)
    {
        UserId = userId;
        Bio = bio;
        UpdatedAt = now;
    }

    public Guid UserId { get; private set; }

    public string? Bio { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Creates a profile, or returns the first validation error.</summary>
    public static Result<UserProfile, Error> Create(Guid userId, string? bio, DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            return Errors.Validation.ValueIsRequired("UserId");
        }

        var normalized = NormalizeBio(bio);
        var valid = CheckBio(normalized);
        if (valid.IsFailure)
        {
            return valid.Error;
        }

        return new UserProfile(userId, normalized, now);
    }

    /// <summary>Replaces the bio. A blank one removes it.</summary>
    public UnitResult<Error> ChangeBio(string? bio, DateTimeOffset now)
    {
        var normalized = NormalizeBio(bio);
        var valid = CheckBio(normalized);
        if (valid.IsFailure)
        {
            return valid;
        }

        Bio = normalized;
        UpdatedAt = now;
        return UnitResult.Success<Error>();
    }

    /// <summary>The form in which a bio is checked and saved: trimmed, or <c>null</c> when blank.</summary>
    public static string? NormalizeBio(string? bio) => string.IsNullOrWhiteSpace(bio) ? null : bio.Trim();

    private static UnitResult<Error> CheckBio(string? bio)
    {
        if (bio?.Length > BioMaxLength)
        {
            return Errors.Validation.ValueTooLong("Bio", BioMaxLength);
        }

        if (!ProfileText.IsAllowedInBio(bio))
        {
            return ProfileErrors.InvalidCharacters("Bio");
        }

        return UnitResult.Success<Error>();
    }
}
