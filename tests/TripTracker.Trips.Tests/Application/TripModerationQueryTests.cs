using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Trips.Application;
using TripTracker.Trips.Domain;
using TripTracker.Trips.Persistence;

namespace TripTracker.Trips.Tests.Application;

/// <summary>The moderation list and count over the real EF Core queries, on the in-memory provider.</summary>
public class TripModerationQueryTests
{
    private static readonly DateTimeOffset Created = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly DbContextOptions<TripsDbContext> _options =
        new DbContextOptionsBuilder<TripsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;

    private int _minutes;

    /// <summary>Stores a trip, created a minute after the previous one unless a time is given.</summary>
    private Trip Seed(
        string title,
        TripAccessLevel level,
        bool hidden = false,
        TripAccessLevel? changedAfterwards = null,
        DateTimeOffset? createdAt = null)
    {
        var at = createdAt ?? Created.AddMinutes(++_minutes);
        var trip = Trip.Create(Guid.NewGuid(), title, "About " + title, new(2026, 7, 1), new(2026, 7, 9), at).Value;
        trip.ChangeAccessLevel(level, at);
        if (hidden)
        {
            Assert.True(trip.Hide(at).IsSuccess);
        }

        if (changedAfterwards is { } later)
        {
            trip.ChangeAccessLevel(later, at);
        }

        using var db = new TripsDbContext(_options);
        db.Trips.Add(trip);
        db.SaveChanges();
        return trip;
    }

    private async Task<Result<PagedList<ModerationTripDto>, Error>> List(ListModerationTripsQuery? query = null)
    {
        await using var db = new TripsDbContext(_options);
        return await new TripModerationQueryService(new TripModerationListing(db))
            .ListAsync(query ?? new ListModerationTripsQuery(), CancellationToken.None);
    }

    private async Task<IReadOnlyList<string>> Titles(bool? hidden) =>
        (await List(new ListModerationTripsQuery { Hidden = hidden })).Value.Items.Select(t => t.Title).ToList();

    /// <summary>One trip of each kind, oldest first.</summary>
    private void SeedEveryKind()
    {
        Seed("public", TripAccessLevel.Public);
        Seed("private", TripAccessLevel.Private);
        Seed("by link", TripAccessLevel.ByLink);
        Seed("hidden", TripAccessLevel.Public, hidden: true);
        Seed("hidden, then private", TripAccessLevel.Public, hidden: true, changedAfterwards: TripAccessLevel.Private);
        Seed("hidden, then by link", TripAccessLevel.Public, hidden: true, changedAfterwards: TripAccessLevel.ByLink);
    }

    [Fact]
    public async Task List_ShowsPublicAndHiddenTrips_NewestFirst_AndNoOthers()
    {
        SeedEveryKind();

        var titles = await Titles(hidden: null);

        Assert.Equal(["hidden, then by link", "hidden, then private", "hidden", "public"], titles);
    }

    [Fact]
    public async Task List_OfHiddenTrips_IncludesThoseTheOwnerMadePrivateSince()
    {
        SeedEveryKind();

        var titles = await Titles(hidden: true);

        Assert.Equal(["hidden, then by link", "hidden, then private", "hidden"], titles);
    }

    [Fact]
    public async Task List_OfVisibleTrips_HasOnlyPublicOnes()
    {
        SeedEveryKind();

        var titles = await Titles(hidden: false);

        Assert.Equal(["public"], titles);
    }

    [Fact]
    public async Task List_ReturnsWhatAModeratorNeeds()
    {
        var trip = Seed("hidden", TripAccessLevel.Public, hidden: true, changedAfterwards: TripAccessLevel.Private);

        var item = Assert.Single((await List()).Value.Items);

        Assert.Equal(
            new ModerationTripDto(
                trip.Id,
                trip.OwnerId,
                "hidden",
                "About hidden",
                new(2026, 7, 1),
                new(2026, 7, 9),
                TripAccessLevel.Private,
                IsHidden: true,
                trip.CreatedAt,
                trip.UpdatedAt),
            item);
    }

    // The share token opens a trip to whoever has it, so a moderator must not receive it.
    [Fact]
    public void ModerationTrip_HasNoRoomForAShareToken()
    {
        Assert.DoesNotContain(
            typeof(ModerationTripDto).GetProperties(),
            p => p.Name.Contains("Token", StringComparison.OrdinalIgnoreCase));
    }

    // Trips created at the same moment must still have one order, or pages would repeat and skip trips.
    [Fact]
    public async Task List_PagesThroughTripsCreatedAtTheSameTime_WithoutRepeatingAny()
    {
        var created = Enumerable.Range(0, 7)
            .Select(i => Seed($"trip {i}", TripAccessLevel.Public, createdAt: Created).Id)
            .ToList();

        var seen = new List<Guid>();
        for (var page = 1; page <= 4; page++)
        {
            var result = (await List(new ListModerationTripsQuery { Page = page, PageSize = 2 })).Value;
            Assert.Equal(7, result.TotalCount);
            Assert.Equal(page < 4, result.HasNextPage);
            seen.AddRange(result.Items.Select(t => t.Id));
        }

        Assert.Equal(created.Order(), seen);
    }

    [Fact]
    public async Task List_AtTheHighestPage_IsEmpty_ButKeepsTheTotal()
    {
        Seed("public", TripAccessLevel.Public);

        var page = (await List(new ListModerationTripsQuery
        {
            Page = ListModerationTripsQuery.MaxPage,
            PageSize = ListModerationTripsQuery.MaxPageSize,
        })).Value;

        Assert.Empty(page.Items);
        Assert.Equal(1, page.TotalCount);
        Assert.False(page.HasNextPage);
    }

    [Fact]
    public async Task List_ByDefault_UsesTheFirstPageOfTheDefaultSize()
    {
        var page = (await List()).Value;

        Assert.Equal((1, ListModerationTripsQuery.DefaultPageSize), (page.Page, page.PageSize));
    }

    [Theory]
    [InlineData(0, 20, "value.too.small", "Page")]
    [InlineData(ListModerationTripsQuery.MaxPage + 1, 20, "value.too.large", "Page")]
    [InlineData(int.MaxValue, 100, "value.too.large", "Page")]
    [InlineData(1, 0, "value.is.invalid", "PageSize")]
    [InlineData(1, ListModerationTripsQuery.MaxPageSize + 1, "value.is.invalid", "PageSize")]
    public async Task List_WithAPageOutOfRange_IsAValidationError(int page, int pageSize, string code, string field)
    {
        var result = await List(new ListModerationTripsQuery { Page = page, PageSize = pageSize });

        Assert.True(result.IsFailure);
        Assert.Equal((ErrorType.VALIDATION, code, field), (result.Error.Type, result.Error.Code, result.Error.InvalidField));
    }

    [Fact]
    public async Task CountAll_CountsEveryTripWhateverItsLevel()
    {
        SeedEveryKind();
        await using var db = new TripsDbContext(_options);

        var count = await new TripModerationQueryService(new TripModerationListing(db))
            .CountAllAsync(CancellationToken.None);

        Assert.Equal(6, count);
    }
}
