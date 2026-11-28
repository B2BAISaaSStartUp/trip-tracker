using CSharpFunctionalExtensions;
using TripTracker.Identity.Contracts;
using TripTracker.Profile.Contracts;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Api.Adapters;

/// <summary>
/// Gives Profile the account name, which Identity owns (FR-05). It lives in the API project, which already knows both
/// modules, so Profile does not have to depend on Identity. Errors are passed on unchanged.
/// </summary>
public sealed class IdentityProfileAccount : IProfileAccount
{
    private readonly IAuthService _auth;
    private readonly IDisplayNameService _names;

    public IdentityProfileAccount(IAuthService auth, IDisplayNameService names)
    {
        _auth = auth;
        _names = names;
    }

    public async Task<Result<string, Error>> GetDisplayNameAsync(CancellationToken ct)
    {
        var user = await _auth.GetCurrentUserAsync(ct);
        return user.Map(u => u.DisplayName);
    }

    public async Task<Result<string, Error>> ChangeDisplayNameAsync(string displayName, CancellationToken ct)
    {
        var user = await _names.ChangeOwnAsync(displayName, ct);
        return user.Map(u => u.DisplayName);
    }
}
