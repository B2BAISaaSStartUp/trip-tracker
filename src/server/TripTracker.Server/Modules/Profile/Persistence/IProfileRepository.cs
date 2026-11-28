using TripTracker.Profile.Domain;

namespace TripTracker.Profile.Persistence;

/// <summary>
/// Storage for profiles and avatars. Everything above the Persistence layer depends only on this interface, so moving
/// to <c>IDataAccess</c> later changes only its implementation. The <c>Try</c> methods report that another request
/// changed the data a moment ago, so the caller can read it again.
/// </summary>
internal interface IProfileRepository
{
    Task<UserProfile?> GetProfileAsync(Guid userId, CancellationToken ct);

    /// <summary>Adds a profile. Returns <c>false</c> when the user already has one.</summary>
    Task<bool> TryAddProfileAsync(UserProfile profile, CancellationToken ct);

    /// <summary>Saves changes made to a profile returned by this repository.</summary>
    Task SaveProfileAsync(UserProfile profile, CancellationToken ct);

    /// <summary>Tells whether the user has an avatar, without loading the image.</summary>
    Task<bool> HasAvatarAsync(Guid userId, CancellationToken ct);

    Task<Avatar?> GetAvatarAsync(Guid userId, CancellationToken ct);

    /// <summary>Adds an avatar. Returns <c>false</c> when the user already has one.</summary>
    Task<bool> TryAddAvatarAsync(Avatar avatar, CancellationToken ct);

    /// <summary>
    /// Saves changes made to an avatar returned by this repository. Returns <c>false</c> when it was removed meanwhile.
    /// </summary>
    Task<bool> TrySaveAvatarAsync(Avatar avatar, CancellationToken ct);

    /// <summary>Removes the user's avatar. Removing a missing avatar is not an error.</summary>
    Task RemoveAvatarAsync(Guid userId, CancellationToken ct);
}
