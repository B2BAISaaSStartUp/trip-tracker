using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Trips.Application;
using TripTracker.Trips.Domain;
using TripTracker.Trips.Persistence;
using TripTracker.Trips.Tests.Fakes;

namespace TripTracker.Trips.Tests.Persistence;

/// <summary>
/// A trip deleted while its owner changes it, with the real repository on the in-memory provider. The editing
/// request's context reads the trip first, so that its write comes after another context deleted the row.
/// </summary>
public class TripOwnerChangeConflictTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly DbContextOptions<TripsDbContext> _options =
        new DbContextOptionsBuilder<TripsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;

    private readonly FakeCurrentUser _user = new();

    private async Task<Guid> SeedOwnTrip()
    {
        _user.SignInAs(TripsTestBed.Owner);
        var trip = Trip.Create(TripsTestBed.Owner, "Alps", null, new(2026, 7, 1), new(2026, 7, 9), Now).Value;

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

    private TripService Service(TripRepository repository) =>
        new(repository, new TripAccessService(repository), _user, [], TimeProvider.System);

    private static Task<Result<TripDto, Error>> Change(TripService service, Guid tripId, bool accessLevel) =>
        accessLevel
            ? service.ChangeAccessLevelAsync(tripId, TripAccessLevel.Public, CancellationToken.None)
            : service.UpdateAsync(
                tripId,
                new UpdateTripRequest("New title", null, new(2026, 8, 1), new(2026, 8, 5)),
                CancellationToken.None);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OwnersChange_OfATripDeletedMeanwhile_IsNotFound(bool accessLevel)
    {
        var id = await SeedOwnTrip();
        await using var db = new TripsDbContext(_options);
        var repository = new TripRepository(db);
        Assert.NotNull(await repository.GetByIdAsync(id, CancellationToken.None));
        await DeleteInAnotherRequest(id);

        var result = await Change(Service(repository), id, accessLevel);

        Assert.True(result.IsFailure);
        Assert.Equal((ErrorType.NOT_FOUND, "trip.not.found"), (result.Error.Type, result.Error.Code));
        Assert.Empty(db.ChangeTracker.Entries());
        await using var reader = new TripsDbContext(_options);
        Assert.Equal(0, await reader.Trips.CountAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OwnersChange_OfAnExistingTrip_IsSaved(bool accessLevel)
    {
        var id = await SeedOwnTrip();
        await using (var db = new TripsDbContext(_options))
        {
            var result = await Change(Service(new TripRepository(db)), id, accessLevel);

            Assert.True(result.IsSuccess);
        }

        await using var reader = new TripsDbContext(_options);
        var stored = await reader.Trips.SingleAsync();
        Assert.Equal(accessLevel ? "Alps" : "New title", stored.Title.Value);
        Assert.Equal(accessLevel ? TripAccessLevel.Public : TripAccessLevel.Private, stored.AccessLevel);
    }
}
