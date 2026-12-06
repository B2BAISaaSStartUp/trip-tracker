using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Web.Models;

/// <summary>
/// The wording of what goes wrong in the administrator's section. It depends only on the error code and kind,
/// never on the text the server sent, so that no technical detail reaches the screen.
/// </summary>
public static class AdminMessages
{
    private const string NetworkPrefix = "client.network.";

    /// <summary>Shown when a list or the statistics cannot be loaded.</summary>
    public static ApiError Load(IReadOnlyList<ApiError> errors) => new(
        "client.admin.not.loaded",
        LoadText(errors),
        ErrorType.FAILURE);

    /// <summary>Shown next to a row when its block, unblock, hide or restore failed.</summary>
    public static string Action(IReadOnlyList<ApiError> errors)
    {
        foreach (var error in errors)
        {
            var known = error.Code switch
            {
                "auth.admin.cannot.be.blocked" => "Administrator accounts cannot be blocked.",
                "trip.moderation.not.public" => "Only public trips can be hidden. The owner may have changed this trip.",
                "auth.user.not.found" or "trip.not.found" => "This item no longer exists. Refresh the list.",
                "auth.user.changed.concurrently" => "The account was changed at the same time. Try again.",
                _ => null,
            };
            if (known is not null)
            {
                return known;
            }
        }

        return errors.Any(IsNetwork)
            ? NetworkText
            : errors.Any(IsNotAllowed)
                ? "You are not allowed to do this."
                : "The action failed. Try again later.";
    }

    private static string NetworkText => "Could not reach the server. Check your connection and try again.";

    private static string LoadText(IReadOnlyList<ApiError> errors) =>
        errors.Any(IsNetwork)
            ? NetworkText
            : errors.Any(IsNotAllowed)
                ? "You are not allowed to see this."
                : "This could not be loaded. Try again later.";

    private static bool IsNetwork(ApiError error) => error.Code.StartsWith(NetworkPrefix, StringComparison.Ordinal);

    private static bool IsNotAllowed(ApiError error) => error.Type is ErrorType.UNAUTHORIZED or ErrorType.FORBIDDEN;
}
