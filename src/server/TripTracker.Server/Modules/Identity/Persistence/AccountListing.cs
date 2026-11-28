using Microsoft.EntityFrameworkCore;
using TripTracker.Identity.Domain;
using TripTracker.SharedKernel.TripTracker.Core;

namespace TripTracker.Identity.Persistence;

/// <summary>EF Core implementation of <see cref="IAccountListing"/>.</summary>
internal sealed class AccountListing : IAccountListing
{
    private readonly IdentityStoreDbContext _db;

    public AccountListing(IdentityStoreDbContext db)
    {
        _db = db;
    }

    public async Task<PagedList<AppUser>> ListAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        var accounts = _db.Users.AsNoTracking();

        if (search is not null)
        {
            // ASP.NET Core Identity stores the e-mail a second time in this upper-case form. Contains matches the
            // text literally, so "%" and "_" have no special meaning.
            var term = search.ToUpperInvariant();
            accounts = accounts.Where(u =>
                u.NormalizedEmail!.Contains(term) || u.DisplayName.ToUpper().Contains(term));
        }

        var total = await accounts.LongCountAsync(ct);
        var items = await accounts
            .OrderByDescending(u => u.CreatedAt)
            .ThenBy(u => u.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedList<AppUser>
        {
            Items = items,
            TotalCount = total,
            Page = page,
            PageSize = pageSize,
        };
    }

    public Task<long> CountAsync(CancellationToken ct) => _db.Users.LongCountAsync(ct);
}
