namespace TripTracker.SharedKernel.TripTracker.Profile;

/// <summary>The signed-in user's profile (FR-05).</summary>
/// <param name="UserId">The account the profile belongs to.</param>
/// <param name="DisplayName">The account's name.</param>
/// <param name="Bio">Free text about the user, or <c>null</c> when none was saved.</param>
/// <param name="HasAvatar">Whether the avatar can be downloaded.</param>
public sealed record ProfileDto(Guid UserId, string DisplayName, string? Bio, bool HasAvatar);
