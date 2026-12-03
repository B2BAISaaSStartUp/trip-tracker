namespace TripTracker.SharedKernel.TripTracker.Tracking;

/// <summary>A point of an uploaded batch that was not stored because it is invalid.</summary>
/// <param name="Index">Position of the point in the request, from 0.</param>
/// <param name="ClientPointId">Id the app gave the point; empty when the point itself was missing.</param>
/// <param name="Code">Error code, for example <c>tracking.point.latitude.invalid</c>.</param>
/// <param name="Message">Readable reason.</param>
public sealed record RejectedTrackPointDto(int Index, Guid ClientPointId, string Code, string Message);
