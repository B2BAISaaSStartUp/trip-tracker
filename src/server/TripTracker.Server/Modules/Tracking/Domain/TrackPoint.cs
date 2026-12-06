using System.Security.Cryptography;
using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Tracking.Domain;

/// <summary>One GPS point of a trip's route. Always created through <see cref="Create"/>; never changed afterwards.</summary>
internal sealed class TrackPoint
{
    /// <summary>How far ahead of the server clock a device clock may be before a point is rejected.</summary>
    public static readonly TimeSpan MaxClockSkew = TimeSpan.FromMinutes(5);

    // Required by EF Core.
    private TrackPoint()
    {
    }

    private TrackPoint(
        Guid tripId,
        Guid recordedBy,
        Guid clientPointId,
        double latitude,
        double longitude,
        double? altitude,
        double? accuracy,
        DateTimeOffset recordedAt,
        DateTimeOffset now)
    {
        Id = IdFor(tripId, clientPointId);
        TripId = tripId;
        RecordedBy = recordedBy;
        ClientPointId = clientPointId;
        Latitude = latitude;
        Longitude = longitude;
        Altitude = altitude;
        Accuracy = accuracy;
        RecordedAt = recordedAt;
        ReceivedAt = now;
    }

    public Guid Id { get; private set; }

    public Guid TripId { get; private set; }

    /// <summary>The user who uploaded the point.</summary>
    public Guid RecordedBy { get; private set; }

    /// <summary>Id given by the app; unique within a trip, which is what makes uploads idempotent (NFR-08).</summary>
    public Guid ClientPointId { get; private set; }

    public double Latitude { get; private set; }

    public double Longitude { get; private set; }

    public double? Altitude { get; private set; }

    public double? Accuracy { get; private set; }

    /// <summary>When the device recorded the point.</summary>
    public DateTimeOffset RecordedAt { get; private set; }

    /// <summary>When the server stored the point.</summary>
    public DateTimeOffset ReceivedAt { get; private set; }

    /// <summary>
    /// Whether the point is kept in the simplified route shown on the map. Set when recording finishes; until then
    /// every point is <c>false</c>.
    /// </summary>
    public bool IsInSimplifiedRoute { get; private set; }

    /// <summary>Records whether route simplification keeps this point.</summary>
    public void SetInSimplifiedRoute(bool isKept) => IsInSimplifiedRoute = isKept;

    /// <summary>
    /// The id of a point, derived from its trip and <see cref="ClientPointId"/> (a name-based UUID, version 8), so
    /// every upload of the same point gives it the same id. EF Core inserts rows in key order; with these ids two
    /// overlapping uploads insert their common points in the same order, so the second waits for the first and
    /// gets a unique key conflict instead of a deadlock.
    /// </summary>
    internal static Guid IdFor(Guid tripId, Guid clientPointId)
    {
        Span<byte> name = stackalloc byte[32];
        tripId.TryWriteBytes(name[..16]);
        clientPointId.TryWriteBytes(name[16..]);

        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(name, hash);

        var bytes = hash[..16].ToArray();
        bytes[7] = (byte)((bytes[7] & 0x0F) | 0x80); // version 8 (the high nibble of byte 7 in the Guid layout)
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80); // RFC 9562 variant
        return new Guid(bytes);
    }

    /// <summary>Creates a point, or returns the first validation error.</summary>
    public static Result<TrackPoint, Error> Create(
        Guid tripId,
        Guid recordedBy,
        Guid clientPointId,
        double latitude,
        double longitude,
        double? altitude,
        double? accuracy,
        DateTimeOffset recordedAt,
        DateTimeOffset now)
    {
        if (tripId == Guid.Empty)
        {
            return Errors.Validation.ValueIsRequired("TripId");
        }

        if (recordedBy == Guid.Empty)
        {
            return Errors.Validation.ValueIsRequired("RecordedBy");
        }

        if (clientPointId == Guid.Empty)
        {
            return Errors.Validation.ValueIsRequired("ClientPointId");
        }

        if (!double.IsFinite(latitude) || latitude is < -90 or > 90)
        {
            return TrackingErrors.InvalidLatitude();
        }

        if (!double.IsFinite(longitude) || longitude is < -180 or > 180)
        {
            return TrackingErrors.InvalidLongitude();
        }

        if (altitude is { } alt && !double.IsFinite(alt))
        {
            return Errors.Validation.ValueIsInvalid("Altitude", "must be a finite number");
        }

        if (accuracy is { } acc && (!double.IsFinite(acc) || acc < 0))
        {
            return Errors.Validation.ValueIsInvalid("Accuracy", "must be a finite number that is not negative");
        }

        if (recordedAt > now + MaxClockSkew)
        {
            return TrackingErrors.RecordedInFuture();
        }

        return new TrackPoint(
            tripId,
            recordedBy,
            clientPointId,
            latitude,
            longitude,
            altitude,
            accuracy,
            recordedAt,
            now);
    }
}
