namespace TripTracker.SharedKernel.TripTracker.Tracking;

/// <summary>
/// What happened to an uploaded batch. Every point is counted once:
/// <c>Received = Stored + Duplicates + Rejected.Count</c>. The app may clear the whole batch from its buffer once
/// it gets this answer: stored and duplicate points are on the server, rejected ones would be rejected again.
/// </summary>
/// <param name="Received">Points in the request.</param>
/// <param name="Stored">Points stored by this request.</param>
/// <param name="Duplicates">Valid points skipped because they were already stored or repeated in the batch.</param>
/// <param name="Rejected">Invalid points, not stored; empty when every point was valid.</param>
public sealed record TrackUploadResultDto(
    int Received,
    int Stored,
    int Duplicates,
    IReadOnlyList<RejectedTrackPointDto> Rejected);
