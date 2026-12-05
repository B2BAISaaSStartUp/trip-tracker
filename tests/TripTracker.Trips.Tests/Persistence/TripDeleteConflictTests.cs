using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.Trips.Application;
using TripTracker.Trips.Contracts;
using TripTracker.Trips.Domain;
using TripTracker.Trips.Persistence;
using TripTracker.Trips.Tests.Fakes;

namespace TripTracker.Trips.Tests.Persistence;

/// <summary>
/// A trip deleted by two requests at once, with the real repository on the in-memory provider. The first request's
/// context reads the trip before the second one deletes it.
/// </summary>
public class TripDeleteConflictTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly DbContextOptions<TripsDbContext> _options =
        new DbContextOptionsBuilder<TripsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;

    private readonly FakeCurrentUser _user = new();

    private async Task<Guid> SeedOwnTrip(string title = "Alps")
    {
        _user.SignInAs(TripsTestBed.Owner);
        var trip = Trip.Create(TripsTestBed.Owner, title, null, new(2026, 7, 1), new(2026, 7, 9), Now).Value;

        await using var db = new TripsDbContext(_options);
        await new TripRepository(db).AddAsync(trip, CancellationToken.None);
        return trip.Id;
    }

    private async Task<UnitResult<Error>> Delete(TripRepository repository, Guid tripId, params ITripDeletionHook[] hooks) =>
        await new TripService(repository, new TripAccessService(repository), _user, hooks, TimeProvider.System)
            .DeleteAsync(tripId, CancellationToken.None);

    private async Task<int> StoredTrips()
    {
        await using var db = new TripsDbContext(_options);
        return await db.Trips.CountAsync();
    }

    [Fact]
    public async Task Delete_OfATripAnotherRequestDeletedMeanwhile_IsNotFound()
    {
        var id = await SeedOwnTrip();
        await using var db = new TripsDbContext(_options);
        var repository = new TripRepository(db);
        Assert.NotNull(await repository.GetByIdAsync(id, CancellationToken.None));
        await using (var other = new TripsDbContext(_options))
        {
            Assert.True((await Delete(new TripRepository(other), id)).IsSuccess);
        }

        var result = await Delete(repository, id);

        Assert.True(result.IsFailure);
        Assert.Equal((ErrorType.NOT_FOUND, "trip.not.found"), (result.Error.Type, result.Error.Code));
        Assert.Empty(db.ChangeTracker.Entries());
        Assert.Equal(0, await StoredTrips());
    }

    // The other request can also finish while this one is still removing what belongs to the trip.
    [Fact]
    public async Task Delete_WhenAnotherRequestFinishesDuringTheHooks_IsNotFound()
    {
        var id = await SeedOwnTrip();
        await using var db = new TripsDbContext(_options);
        var deleteElsewhere = new HookThatRuns(async () =>
        {
            await using var other = new TripsDbContext(_options);
            Assert.True((await Delete(new TripRepository(other), id)).IsSuccess);
        });

        var result = await Delete(new TripRepository(db), id, deleteElsewhere);

        Assert.Equal("trip.not.found", result.Error.Code);
        Assert.Equal(0, await StoredTrips());
    }

    // The route, markers and photos are removed by the hooks, each with its own context. When two requests remove
    // the same rows, the slower one gets a concurrency exception from the hook, before it reaches the trip itself.
    [Fact]
    public async Task Delete_WhenAHookLosesTheRaceForItsRows_ReturnsNotFound()
    {
        var id = await SeedOwnTrip();
        var otherTrip = await SeedOwnTrip("Other");
        await using var db = new TripsDbContext(_options);
        var loseTheRace = new HookThatRuns(async () =>
        {
            // A real concurrency exception of the provider: the row is deleted twice.
            await using var stale = new TripsDbContext(_options);
            var row = await stale.Trips.SingleAsync(t => t.Id == otherTrip);
            await using (var winner = new TripsDbContext(_options))
            {
                winner.Remove(await winner.Trips.SingleAsync(t => t.Id == otherTrip));
                await winner.SaveChangesAsync();
            }

            stale.Remove(row);
            await stale.SaveChangesAsync();
        });
        var later = new HookThatRuns(() => throw new InvalidOperationException("Must not run."));

        var result = await Delete(new TripRepository(db), id, loseTheRace, later);

        Assert.True(result.IsFailure);
        Assert.Equal((ErrorType.NOT_FOUND, "trip.not.found"), (result.Error.Type, result.Error.Code));

        // The trip itself is left to the request that won.
        Assert.Equal(1, await StoredTrips());
    }

    // Only a lost race is an expected outcome; any other failure of a hook is a bug and must not be hidden.
    [Fact]
    public async Task Delete_WhenAHookThrowsSomethingElse_PassesTheExceptionOn()
    {
        var id = await SeedOwnTrip();
        await using var db = new TripsDbContext(_options);
        var broken = new HookThatRuns(() => throw new DbUpdateException("Broken."));

        await Assert.ThrowsAsync<DbUpdateException>(() => Delete(new TripRepository(db), id, broken));

        Assert.Equal(1, await StoredTrips());
    }

    [Fact]
    public async Task Delete_OfAnExistingTrip_RemovesOnlyThatTrip()
    {
        var id = await SeedOwnTrip();
        await SeedOwnTrip("Other");
        await using var db = new TripsDbContext(_options);

        var result = await Delete(new TripRepository(db), id);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, await StoredTrips());
    }

    private sealed class HookThatRuns : ITripDeletionHook
    {
        private readonly Func<Task> _run;

        public HookThatRuns(Func<Task> run)
        {
            _run = run;
        }

        public async Task<UnitResult<Error>> OnTripDeletingAsync(Guid tripId, CancellationToken ct)
        {
            await _run();
            return UnitResult.Success<Error>();
        }
    }
}
