using Microsoft.EntityFrameworkCore;
using TripTracker.Identity.Domain;

namespace TripTracker.Identity.Persistence;

/// <summary>EF Core implementation of <see cref="IAccountStore"/>.</summary>
internal sealed class AccountStore : IAccountStore
{
    private readonly IdentityStoreDbContext _db;

    public AccountStore(IdentityStoreDbContext db)
    {
        _db = db;
    }

    public Task<AccountStanding?> FindStandingAsync(Guid userId, CancellationToken ct) =>
        _db.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new AccountStanding(u.Role, u.IsBlocked, u.SecurityStamp))
            .SingleOrDefaultAsync(ct);

    public async Task<bool> ReloadAsync(AppUser user, CancellationToken ct)
    {
        var entry = _db.Entry(user);
        await entry.ReloadAsync(ct);

        // EF Core stops tracking an entity whose row is gone.
        return entry.State != EntityState.Detached;
    }
}
