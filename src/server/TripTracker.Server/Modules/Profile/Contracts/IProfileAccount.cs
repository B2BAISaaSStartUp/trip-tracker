using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Contracts;

/// <summary>
/// The account data of the signed-in user that Profile needs but another module owns. The host implements it,
/// so Profile does not depend on that module.
/// </summary>
public interface IProfileAccount
{
    /// <summary>Gets the account's name. Fails with NotFound when the account no longer exists.</summary>
    Task<Result<string, Error>> GetDisplayNameAsync(CancellationToken ct);

    /// <summary>
    /// Validates and changes the account's name, and returns it as it was saved. The module that owns accounts
    /// decides which names are valid.
    /// </summary>
    Task<Result<string, Error>> ChangeDisplayNameAsync(string displayName, CancellationToken ct);
}
