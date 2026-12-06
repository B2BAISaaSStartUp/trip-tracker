using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Web.Models;

/// <summary>Errors raised by the client itself, outside the API calls.</summary>
public static class ClientErrors
{
    /// <summary>The API issued a token that this browser already considers expired or cannot read.</summary>
    public static ApiError SessionNotStarted { get; } = new(
        "client.session.not.started",
        "You could not be signed in. Check that your device's date and time are correct.",
        ErrorType.FAILURE);

    /// <summary>
    /// Shown instead of whatever the API said when a trip cannot be loaded, so that no technical detail reaches the
    /// screen.
    /// </summary>
    public static ApiError TripNotLoaded { get; } = new(
        "client.trip.not.loaded",
        "This trip could not be loaded. Check your connection and try again.",
        ErrorType.FAILURE);

    /// <summary>Shown instead of whatever the API said when the photos of a trip cannot be listed.</summary>
    public static ApiError PhotosNotLoaded { get; } = new(
        "client.photos.not.loaded",
        "The photos could not be loaded. Check your connection and try again.",
        ErrorType.FAILURE);
}
