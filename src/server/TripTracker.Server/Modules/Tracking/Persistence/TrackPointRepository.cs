using Microsoft.EntityFrameworkCore;
using Npgsql;
using TripTracker.Tracking.Domain;

namespace TripTracker.Tracking.Persistence;

/// <summary>EF Core implementation of <see cref="ITrackPointRepository"/>.</summary>
internal sealed class TrackPointRepository : ITrackPointRepository
{
    // One retry is enough: after it, every point of the batch is either stored by us or found as stored.
    private const int MaxAttempts = 2;

    private readonly TrackingDbContext _db;

    public TrackPointRepository(TrackingDbContext db)
    {
        _db = db;
    }

    public async Task<int> AddNewAsync(Guid tripId, IReadOnlyList<TrackPoint> points, CancellationToken ct)
    {
        var ids = points.Select(p => p.ClientPointId).ToList();

        for (var attempt = 1; ; attempt++)
        {
            var stored = await _db.TrackPoints
                .AsNoTracking()
                .Where(p => p.TripId == tripId && ids.Contains(p.ClientPointId))
                .Select(p => p.ClientPointId)
                .ToListAsync(ct);
            var storedSet = stored.ToHashSet();

            var fresh = points.Where(p => !storedSet.Contains(p.ClientPointId)).ToList();
            if (fresh.Count == 0)
            {
                return 0;
            }

            _db.TrackPoints.AddRange(fresh);
            try
            {
                await _db.SaveChangesAsync(ct);
                return fresh.Count;
            }
            catch (DbUpdateException e) when (attempt < MaxAttempts && IsUniqueViolation(e))
            {
                // A retry of the same batch stored some of these points between our check and our insert.
                // Forget the failed inserts and check again.
                _db.ChangeTracker.Clear();
            }
        }
    }

    public async Task<IReadOnlyList<TrackPoint>> ListByTripAsync(Guid tripId, CancellationToken ct) =>
        await InRouteOrder(_db.TrackPoints.AsNoTracking().Where(p => p.TripId == tripId)).ToListAsync(ct);

    public async Task<IReadOnlyList<TrackPoint>> ListSimplifiedByTripAsync(Guid tripId, CancellationToken ct) =>
        await InRouteOrder(_db.TrackPoints.AsNoTracking().Where(p => p.TripId == tripId && p.IsInSimplifiedRoute))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<TrackPoint>> ListByTripForChangeAsync(Guid tripId, CancellationToken ct) =>
        await InRouteOrder(_db.TrackPoints.Where(p => p.TripId == tripId)).ToListAsync(ct);

    public Task SaveChangesAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);

    public async Task RemoveAllForTripAsync(Guid tripId, CancellationToken ct)
    {
        var points = await _db.TrackPoints.Where(p => p.TripId == tripId).ToListAsync(ct);
        _db.TrackPoints.RemoveRange(points);
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>The route order: by recording time, ties broken the same way every time.</summary>
    internal static IQueryable<TrackPoint> InRouteOrder(IQueryable<TrackPoint> points) =>
        points.OrderBy(p => p.RecordedAt).ThenBy(p => p.ReceivedAt).ThenBy(p => p.Id);

    private static bool IsUniqueViolation(DbUpdateException e) =>
        e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
