using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using TripTracker.Tracking.Domain;
using TripTracker.Tracking.Persistence;

namespace TripTracker.Tracking.Tests.Persistence;

/// <summary>Checks the EF Core mapping without a database: model shape, SQL translation and round trip.</summary>
public class TrackingDbContextTests
{
    // Never opened: ToQueryString and the model do not connect. Contains no real credentials.
    private const string OfflineConnectionString = "Host=localhost;Database=offline";

    private static TrackingDbContext NewNpgsqlContext() =>
        new(new DbContextOptionsBuilder<TrackingDbContext>().UseNpgsql(OfflineConnectionString).Options);

    private static TrackingDbContext NewInMemoryContext(string name) =>
        new(new DbContextOptionsBuilder<TrackingDbContext>().UseInMemoryDatabase(name).Options);

    private static TrackPoint NewPoint(Guid tripId, Guid? clientPointId = null, int minute = 0)
    {
        var now = new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.Zero);
        return TrackPoint.Create(
            tripId,
            Guid.NewGuid(),
            clientPointId ?? Guid.NewGuid(),
            50.45,
            30.52,
            null,
            null,
            now.AddMinutes(minute - 60),
            now).Value;
    }

    [Fact]
    public void Model_UsesTrackingSchemaAndTable()
    {
        using var db = NewNpgsqlContext();

        var entity = db.Model.FindEntityType(typeof(TrackPoint))!;

        Assert.Equal("tracking", entity.GetSchema());
        Assert.Equal("track_points", entity.GetTableName());
    }

    [Fact]
    public void Model_HasUniqueIndexOnTripAndClientPointId()
    {
        using var db = NewNpgsqlContext();

        var entity = db.Model.FindEntityType(typeof(TrackPoint))!;
        var index = entity.GetIndexes().Single(i =>
            i.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(TrackPoint.TripId), nameof(TrackPoint.ClientPointId) }));

        Assert.True(index.IsUnique);
    }

    // Filled by route simplification later; the column exists from the first migration so no second one is needed.
    [Fact]
    public void Model_HasRequiredSimplifiedRouteFlag()
    {
        using var db = NewNpgsqlContext();

        var flag = db.Model.FindEntityType(typeof(TrackPoint))!.FindProperty(nameof(TrackPoint.IsInSimplifiedRoute))!;

        Assert.Equal("boolean", flag.GetColumnType());
        Assert.False(flag.IsNullable);
    }

    [Fact]
    public void ExistingPointsQuery_TranslatesToSql()
    {
        using var db = NewNpgsqlContext();
        var tripId = Guid.NewGuid();
        var ids = new List<Guid> { Guid.NewGuid() };

        var sql = db.TrackPoints
            .Where(p => p.TripId == tripId && ids.Contains(p.ClientPointId))
            .Select(p => p.ClientPointId)
            .ToQueryString();

        Assert.Contains("FROM tracking.track_points", sql);
    }

    [Fact]
    public void SimplifiedRouteQuery_TranslatesToSql()
    {
        using var db = NewNpgsqlContext();
        var tripId = Guid.NewGuid();

        var sql = TrackPointRepository
            .InRouteOrder(db.TrackPoints.Where(p => p.TripId == tripId && p.IsInSimplifiedRoute))
            .ToQueryString();

        Assert.Contains("\"IsInSimplifiedRoute\"", sql);
        Assert.Contains("ORDER BY", sql);
    }

    [Fact]
    public async Task SimplifiedFlag_ChangedAndSaved_IsReadBack()
    {
        var name = Guid.NewGuid().ToString();
        var trip = Guid.NewGuid();
        var first = NewPoint(trip, minute: 0);
        var second = NewPoint(trip, minute: 1);

        await using (var writer = NewInMemoryContext(name))
        {
            await new TrackPointRepository(writer).AddNewAsync(trip, [first, second], CancellationToken.None);
        }

        await using (var changer = NewInMemoryContext(name))
        {
            var repository = new TrackPointRepository(changer);
            var points = await repository.ListByTripForChangeAsync(trip, CancellationToken.None);
            points[0].SetInSimplifiedRoute(true);
            await repository.SaveChangesAsync(CancellationToken.None);
        }

        await using var reader = NewInMemoryContext(name);
        var simplified = await new TrackPointRepository(reader).ListSimplifiedByTripAsync(trip, CancellationToken.None);
        Assert.Equal(first.Id, Assert.Single(simplified).Id);
    }

    /// <summary>
    /// Plays an overlapping upload: before this context's insert reaches the database, <paramref name="otherRequest"/>
    /// stores some of the same points, and PostgreSQL answers with a unique key violation (23505).
    /// </summary>
    private sealed class OverlappingUpload(Func<Task> otherRequest, int conflicts = 1, Func<Exception>? error = null)
        : SaveChangesInterceptor
    {
        private int _left = conflicts;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (_left-- <= 0)
            {
                return result;
            }

            await otherRequest();
            throw error?.Invoke() ?? new DbUpdateException(
                "duplicate key",
                new PostgresException("duplicate key value violates unique constraint", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation));
        }
    }

    /// <summary>How Npgsql reports a deadlock: as a transient failure around the update exception.</summary>
    private static Exception Deadlock() =>
        new InvalidOperationException(
            "An exception has been raised that is likely due to a transient failure.",
            new DbUpdateException(
                "An error occurred while saving the entity changes.",
                new PostgresException("deadlock detected", "ERROR", "ERROR", PostgresErrorCodes.DeadlockDetected)));

    private static TrackingDbContext NewInMemoryContext(string name, IInterceptor interceptor) =>
        new(new DbContextOptionsBuilder<TrackingDbContext>().UseInMemoryDatabase(name).AddInterceptors(interceptor).Options);

    // TT-27: two uploads of the same batch overlap; the loser checks again and stores only what is still missing.
    [Fact]
    public async Task AddNew_WhenAnotherUploadStoresTheSamePointFirst_RetriesAndStoresTheRest()
    {
        var name = Guid.NewGuid().ToString();
        var trip = Guid.NewGuid();
        var shared = Guid.NewGuid();
        var mine = NewPoint(trip, shared);
        var onlyMine = NewPoint(trip, minute: 1);

        var interceptor = new OverlappingUpload(async () =>
        {
            await using var other = NewInMemoryContext(name);
            other.TrackPoints.Add(NewPoint(trip, shared));
            await other.SaveChangesAsync();
        });

        await using (var db = NewInMemoryContext(name, interceptor))
        {
            var added = await new TrackPointRepository(db).AddNewAsync(trip, [mine, onlyMine], CancellationToken.None);
            Assert.Equal(1, added);
        }

        await using var reader = NewInMemoryContext(name);
        var route = await new TrackPointRepository(reader).ListByTripAsync(trip, CancellationToken.None);
        Assert.Equal(2, route.Count);
        Assert.Single(route, p => p.ClientPointId == shared);
        Assert.Contains(route, p => p.Id == onlyMine.Id);
    }

    // Live check (TT-30): two first uploads at once deadlocked in PostgreSQL and one got HTTP 500.
    [Fact]
    public async Task AddNew_WhenTheOtherUploadWinsADeadlock_RetriesAndStoresTheRest()
    {
        var name = Guid.NewGuid().ToString();
        var trip = Guid.NewGuid();
        var shared = Guid.NewGuid();
        var onlyMine = NewPoint(trip, minute: 1);

        var interceptor = new OverlappingUpload(
            async () =>
            {
                await using var other = NewInMemoryContext(name);
                other.TrackPoints.Add(NewPoint(trip, shared));
                await other.SaveChangesAsync();
            },
            error: Deadlock);

        await using (var db = NewInMemoryContext(name, interceptor))
        {
            var added = await new TrackPointRepository(db).AddNewAsync(trip, [NewPoint(trip, shared), onlyMine], CancellationToken.None);
            Assert.Equal(1, added);
        }

        await using var reader = NewInMemoryContext(name);
        var route = await new TrackPointRepository(reader).ListByTripAsync(trip, CancellationToken.None);
        Assert.Equal(2, route.Count);
        Assert.Single(route, p => p.ClientPointId == shared);
    }

    // The attempts are limited: a conflict that keeps happening is not hidden.
    [Fact]
    public async Task AddNew_WhenTheConflictRepeats_Throws()
    {
        var name = Guid.NewGuid().ToString();
        var trip = Guid.NewGuid();
        var interceptor = new OverlappingUpload(() => Task.CompletedTask, conflicts: 3);

        await using var db = NewInMemoryContext(name, interceptor);

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            new TrackPointRepository(db).AddNewAsync(trip, [NewPoint(trip)], CancellationToken.None));
    }

    [Fact]
    public async Task AddNew_TwiceWithTheSamePoints_StoresThemOnce()
    {
        var name = Guid.NewGuid().ToString();
        var tripId = Guid.NewGuid();
        var clientPointId = Guid.NewGuid();

        await using (var first = NewInMemoryContext(name))
        {
            var added = await new TrackPointRepository(first).AddNewAsync(tripId, [NewPoint(tripId, clientPointId)], CancellationToken.None);
            Assert.Equal(1, added);
        }

        await using (var second = NewInMemoryContext(name))
        {
            var added = await new TrackPointRepository(second).AddNewAsync(
                tripId,
                [NewPoint(tripId, clientPointId), NewPoint(tripId)],
                CancellationToken.None);
            Assert.Equal(1, added);
        }

        await using var reader = NewInMemoryContext(name);
        var route = await new TrackPointRepository(reader).ListByTripAsync(tripId, CancellationToken.None);
        Assert.Equal(2, route.Count);
    }

    [Fact]
    public async Task ListAndRemove_WorkPerTrip()
    {
        var name = Guid.NewGuid().ToString();
        var trip = Guid.NewGuid();
        var otherTrip = Guid.NewGuid();
        var late = NewPoint(trip, minute: 30);
        var early = NewPoint(trip, minute: 10);

        await using (var writer = NewInMemoryContext(name))
        {
            var repository = new TrackPointRepository(writer);
            await repository.AddNewAsync(trip, [late, early], CancellationToken.None);
            await repository.AddNewAsync(otherTrip, [NewPoint(otherTrip)], CancellationToken.None);
        }

        await using (var reader = NewInMemoryContext(name))
        {
            var route = await new TrackPointRepository(reader).ListByTripAsync(trip, CancellationToken.None);
            Assert.Equal(new[] { early.Id, late.Id }, route.Select(p => p.Id));
        }

        await using (var remover = NewInMemoryContext(name))
        {
            await new TrackPointRepository(remover).RemoveAllForTripAsync(trip, CancellationToken.None);
        }

        await using var check = NewInMemoryContext(name);
        Assert.Empty(await new TrackPointRepository(check).ListByTripAsync(trip, CancellationToken.None));
        Assert.Single(await new TrackPointRepository(check).ListByTripAsync(otherTrip, CancellationToken.None));
    }
}
