using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Tracking;
using TripTracker.Tracking.Contracts;
using TripTracker.Tracking.Domain;
using TripTracker.Tracking.Persistence;

namespace TripTracker.Tracking.Application;

internal sealed class TrackingService : ITrackingService, ITrackingTripCleanup
{
    private readonly ITrackPointRepository _repository;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _clock;

    public TrackingService(ITrackPointRepository repository, ICurrentUser currentUser, TimeProvider clock)
    {
        _repository = repository;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task<Result<TrackUploadResultDto, Error>> UploadPointsAsync(
        Guid tripId,
        UploadTrackPointsRequest request,
        CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return TrackingErrors.NotAuthenticated();
        }

        var incoming = request?.Points;
        if (incoming is null || incoming.Count == 0)
        {
            return TrackingErrors.EmptyBatch();
        }

        if (incoming.Count > UploadTrackPointsRequest.MaxPoints)
        {
            return TrackingErrors.BatchTooLarge(UploadTrackPointsRequest.MaxPoints);
        }

        var now = _clock.GetUtcNow();
        var points = new List<TrackPoint>(incoming.Count);
        var rejected = new List<RejectedTrackPointDto>();
        for (var i = 0; i < incoming.Count; i++)
        {
            var p = incoming[i];
            if (p is null)
            {
                var missing = Errors.Validation.ValueIsRequired($"Points[{i}]");
                rejected.Add(new RejectedTrackPointDto(i, Guid.Empty, missing.Code, missing.Message));
                continue;
            }

            var point = TrackPoint.Create(
                tripId,
                _currentUser.UserId,
                p.ClientPointId,
                p.Latitude,
                p.Longitude,
                p.Altitude,
                p.Accuracy,
                p.RecordedAt,
                now);
            if (point.IsFailure)
            {
                // One bad point must not block the rest of the batch: it is reported and skipped.
                rejected.Add(new RejectedTrackPointDto(i, p.ClientPointId, point.Error.Code, point.Error.Message));
                continue;
            }

            points.Add(point.Value);
        }

        // The app may put the same point into a batch twice (for example after a crash while buffering).
        // The first copy wins.
        var unique = points.DistinctBy(p => p.ClientPointId).ToList();

        var stored = unique.Count == 0 ? 0 : await _repository.AddNewAsync(tripId, unique, ct);
        return new TrackUploadResultDto(incoming.Count, stored, points.Count - stored, rejected);
    }

    public async Task<Result<IReadOnlyList<TrackPointDto>, Error>> GetRouteAsync(Guid tripId, CancellationToken ct)
    {
        var points = await _repository.ListByTripAsync(tripId, ct);
        return ToDtos(points);
    }

    public async Task<Result<IReadOnlyList<TrackPointDto>, Error>> GetSimplifiedRouteAsync(Guid tripId, CancellationToken ct)
    {
        var points = await _repository.ListSimplifiedByTripAsync(tripId, ct);
        if (points.Count == 0)
        {
            // Never finished: nothing is marked yet, so the full route is the best answer.
            points = await _repository.ListByTripAsync(tripId, ct);
        }

        return ToDtos(points);
    }

    public async Task<Result<TrackSummaryDto, Error>> GetSummaryAsync(Guid tripId, CancellationToken ct)
    {
        var points = await _repository.ListByTripAsync(tripId, ct);
        if (points.Count == 0)
        {
            return new TrackSummaryDto(0, 0, null, null, 0);
        }

        var meters = RouteGeometry.LengthMeters(points.Select(p => (p.Latitude, p.Longitude)).ToList());
        var moving = RouteGeometry.MovingTime(points.Select(p => (p.Latitude, p.Longitude, p.RecordedAt)).ToList());
        return new TrackSummaryDto(
            Math.Round(meters / 1000, 3),
            points.Count,
            points[0].RecordedAt,
            points[^1].RecordedAt,
            (long)moving.TotalSeconds);
    }

    public async Task<UnitResult<Error>> FinishRecordingAsync(Guid tripId, CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return TrackingErrors.NotAuthenticated();
        }

        // Recomputed from all points every time, so finishing again after a late upload is safe.
        var points = await _repository.ListByTripForChangeAsync(tripId, ct);
        if (points.Count == 0)
        {
            return UnitResult.Success<Error>();
        }

        var keep = RouteGeometry.Simplify(
            points.Select(p => (p.Latitude, p.Longitude)).ToList(),
            RouteGeometry.SimplificationToleranceMeters);
        for (var i = 0; i < points.Count; i++)
        {
            points[i].SetInSimplifiedRoute(keep[i]);
        }

        await _repository.SaveChangesAsync(ct);
        return UnitResult.Success<Error>();
    }

    public async Task<UnitResult<Error>> DeleteAllForTripAsync(Guid tripId, CancellationToken ct)
    {
        await _repository.RemoveAllForTripAsync(tripId, ct);
        return UnitResult.Success<Error>();
    }

    private static Result<IReadOnlyList<TrackPointDto>, Error> ToDtos(IReadOnlyList<TrackPoint> points)
    {
        IReadOnlyList<TrackPointDto> dtos = points.Select(p => p.ToDto()).ToList();
        return Result.Success<IReadOnlyList<TrackPointDto>, Error>(dtos);
    }
}
