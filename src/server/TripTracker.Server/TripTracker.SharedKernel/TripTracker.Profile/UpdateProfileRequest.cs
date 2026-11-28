namespace TripTracker.SharedKernel.TripTracker.Profile;

/// <summary>Request to change the name and bio (FR-05). Both are replaced; a missing or blank <c>Bio</c> removes it.</summary>
public sealed record UpdateProfileRequest(string DisplayName, string? Bio);
