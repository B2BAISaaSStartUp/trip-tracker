namespace TripTracker.SharedKernel.TripTracker.Trips;

/// <summary>
/// A trip as an administrator sees it when moderating (FR-21). It has no share token: a moderator must not get the
/// secret that opens a trip.
/// </summary>
/// <param name="Id">Trip id.</param>
/// <param name="OwnerId">The account that owns the trip.</param>
/// <param name="Title">Title.</param>
/// <param name="Description">Description, if any.</param>
/// <param name="StartDate">First day.</param>
/// <param name="EndDate">Last day.</param>
/// <param name="AccessLevel">
/// Who the owner lets see the trip. A hidden trip may have been made private or shared by link since it was hidden.
/// </param>
/// <param name="IsHidden">Whether moderation hid the trip.</param>
/// <param name="CreatedAt">When the trip was created.</param>
/// <param name="UpdatedAt">When the trip last changed.</param>
public sealed record ModerationTripDto(
    Guid Id,
    Guid OwnerId,
    string Title,
    string? Description,
    DateOnly StartDate,
    DateOnly EndDate,
    TripAccessLevel AccessLevel,
    bool IsHidden,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
