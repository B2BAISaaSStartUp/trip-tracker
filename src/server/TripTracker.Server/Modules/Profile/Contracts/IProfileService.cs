using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.Profile;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Contracts;

/// <summary>
/// The signed-in user's own profile (FR-05). No operation takes a user id, so nobody can read or change
/// another user's profile.
/// </summary>
public interface IProfileService
{
    /// <summary>Gets the profile. A user who saved nothing yet has no bio and no avatar.</summary>
    Task<Result<ProfileDto, Error>> GetAsync(CancellationToken ct);

    /// <summary>Changes the name and bio.</summary>
    Task<Result<ProfileDto, Error>> UpdateAsync(UpdateProfileRequest request, CancellationToken ct);

    /// <summary>Sets or replaces the avatar with a JPEG or PNG file.</summary>
    Task<Result<ProfileDto, Error>> SetAvatarAsync(AvatarUploadRequest request, CancellationToken ct);

    /// <summary>Gets the avatar. Fails with NotFound when there is none.</summary>
    Task<Result<AvatarContent, Error>> GetAvatarAsync(CancellationToken ct);

    /// <summary>Removes the avatar. Removing a missing avatar succeeds.</summary>
    Task<UnitResult<Error>> RemoveAvatarAsync(CancellationToken ct);

    /// <summary>Gets the travel statistics.</summary>
    Task<Result<ProfileStatisticsDto, Error>> GetStatisticsAsync(CancellationToken ct);
}
