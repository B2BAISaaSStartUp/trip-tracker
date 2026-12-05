using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Api.Tests.Support;

/// <summary>
/// The errors a fake answers with. Types and codes of the access errors are those of the Trips module, whose own tests
/// decide when each one is given.
/// </summary>
internal static class Refusals
{
    public static Error Of(ErrorType type) =>
        type switch
        {
            ErrorType.NOT_FOUND => Error.NotFound("trip.not.found", "Trip was not found"),
            ErrorType.FORBIDDEN => Error.Forbidden(
                "trip.access.forbidden",
                "You do not have permission to modify this trip"),
            ErrorType.UNAUTHORIZED => Error.Unauthorized("trip.user.not.authenticated", "You must be signed in to do this"),
            ErrorType.VALIDATION => Error.Validation("value.is.invalid", "A value is invalid"),
            ErrorType.CONFLICT => Error.Conflict("value.changed.concurrently", "Try again"),
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };
}
