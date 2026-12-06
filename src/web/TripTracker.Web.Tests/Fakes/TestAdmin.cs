using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.Trips;

namespace TripTracker.Web.Tests.Fakes;

/// <summary>Accounts, trips and pages as the administrator's calls return them.</summary>
internal static class TestAdmin
{
    public static UserDto User(string email, string displayName, string role = "User", bool blocked = false) => new(
        Guid.NewGuid(),
        email,
        displayName,
        role,
        blocked,
        new DateTimeOffset(2026, 11, 1, 8, 30, 0, TimeSpan.Zero));

    public static ModerationTripDto Trip(
        string title,
        bool hidden = false,
        TripAccessLevel accessLevel = TripAccessLevel.Public) => new(
        Guid.NewGuid(),
        Guid.Parse("6f0c1e4a-3b7d-4c52-9a1e-8d2f5b7c9e10"),
        title,
        null,
        new DateOnly(2026, 7, 1),
        new DateOnly(2026, 7, 9),
        accessLevel,
        hidden,
        new DateTimeOffset(2026, 11, 1, 8, 30, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 11, 2, 9, 0, 0, TimeSpan.Zero));

    public static PagedList<T> Page<T>(int page, int pageSize, long totalCount, params T[] items) =>
        new() { Items = items, TotalCount = totalCount, Page = page, PageSize = pageSize };
}
