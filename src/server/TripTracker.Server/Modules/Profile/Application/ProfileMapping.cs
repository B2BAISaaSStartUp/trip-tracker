using TripTracker.Profile.Domain;
using TripTracker.SharedKernel.TripTracker.Profile;

namespace TripTracker.Profile.Application;

internal static class ProfileMapping
{
    /// <summary>Maps what Profile stores, which is nothing for a user who saved nothing yet, plus the account's name.</summary>
    public static ProfileDto ToDto(this UserProfile? profile, Guid userId, string displayName, bool hasAvatar) =>
        new(userId, displayName, profile?.Bio, hasAvatar);
}
