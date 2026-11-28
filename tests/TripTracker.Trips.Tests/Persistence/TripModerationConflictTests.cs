using Microsoft.EntityFrameworkCore;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Trips.Application;
using TripTracker.Trips.Domain;
using TripTracker.Trips.Persistence;

namespace TripTracker.Trips.Tests.Persistence;

/// <summary>
/// A trip deleted while moderation changes it, with the real repository on the in-memory provider. The moderator's
/// context reads the trip first, so that its write comes after another context deleted the row.
/// </summary>
public class TripModerationConflictTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly DbContextOptions<TripsDbContext> _options =
        new DbContextOptionsBuilder<TripsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;

    private async Task<Guid> SeedPublicTrip(bool hidden)
    {
        var trip = Trip.Create(Guid.NewGuid(), "Alps", null, new(2026, 7, 1), new(2026, 7, 9), Now).Value;
        trip.ChangeAccessLevel(TripAccessLevel.Public, Now);
        if (hidden)
        {
            Assert.True(trip.Hide(Now).IsSuccess);
        }

        await using var db = new TripsDbContext(_options);
        await new TripRepository(db).AddAsync(trip, CancellationToken.None);
        return trip.Id;
    }

    private async Task DeleteInAnotherRequest(Guid tripId)
    {
        await using var db = new TripsDbContext(_options);
        var repository = new TripRepository(db);
        var trip = (await repository.GetByIdAsync(tripId, CancellationToken.None))!;
        Assert.True(await repository.TryRemoveAsync(trip, CancellationToken.None));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HideOrRestore_OfATripDeletedMeanwhile_IsNotFound(bool restore)
    {
        var id = await SeedPublicTrip(hidden: restore);
        await using var db = new TripsDbContext(_options);
        var repository = new TripRepository(db);
        Assert.NotNull(await repository.GetByIdAsync(id, CancellationToken.None));
        await DeleteInAnotherRequest(id);
        var moderation = new TripModerationService(repository, TimeProvider.System);

        var result = restore
            ? await moderation.RestoreAsync(id, CancellationToken.None)
            : await moderation.HideAsync(id, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal((ErrorType.NOT_FOUND, "trip.not.found"), (result.Error.Type, result.Error.Code));
        Assert.Empty(db.ChangeTracker.Entries());
        await using var reader = new TripsDbContext(_options);
        Assert.Equal(0, await reader.Trips.CountAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HideOrRestore_OfAnExistingTrip_IsSaved(bool restore)
    {
        var id = await SeedPublicTrip(hidden: restore);
        await using (var db = new TripsDbContext(_options))
        {
            var moderation = new TripModerationService(new TripRepository(db), TimeProvider.System);

            var result = restore
                ? await moderation.RestoreAsync(id, CancellationToken.None)
                : await moderation.HideAsync(id, CancellationToken.None);

            Assert.True(result.IsSuccess);
        }

        await using var reader = new TripsDbContext(_options);
        Assert.Equal(!restore, (await reader.Trips.SingleAsync()).IsHidden);
    }
}
