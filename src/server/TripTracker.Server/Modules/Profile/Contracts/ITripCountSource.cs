using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Contracts;

/// <summary>
/// Tells how many trips the signed-in user owns. The host implements it, so Profile does not depend on the module
/// that owns trips.
/// </summary>
public interface ITripCountSource
{
    /// <summary>Counts the signed-in user's trips.</summary>
    Task<Result<long, Error>> CountOwnTripsAsync(CancellationToken ct);
}
