using TripTracker.Profile.Contracts;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Domain;

/// <summary>Errors produced by the Profile module.</summary>
internal static class ProfileErrors
{
    public static Error NotAuthenticated() =>
        Error.Unauthorized("profile.user.not.authenticated", "You must be signed in to do this");

    public static Error InvalidCharacters(string field) =>
        Error.Validation("profile.text.invalid", $"{field} contains a character that is not allowed", field);

    public static Error AvatarNotFound() =>
        Error.NotFound("profile.avatar.not.found", "You have no avatar");

    public static Error AvatarChangedConcurrently() =>
        Error.Conflict("profile.avatar.changed.concurrently", "The avatar was changed at the same time; try again");

    public static Error AvatarRequired() =>
        Error.Validation("profile.avatar.required", "A file is required", "File");

    public static Error AvatarTooLarge() =>
        Error.Validation(
            "profile.avatar.too.large",
            $"The file must not exceed {AvatarLimits.MaxFileSizeBytes / (1024 * 1024)} MB",
            "File");

    public static Error AvatarUnsupportedFormat() =>
        Error.Validation("profile.avatar.format.unsupported", "Only JPEG and PNG images are accepted", "File");
}
