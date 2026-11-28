using CSharpFunctionalExtensions;
using TripTracker.Identity.Contracts;
using TripTracker.Identity.Persistence;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Core.Validation;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Identity.Application;

internal sealed class UserDirectoryService : IUserDirectory
{
    private readonly IAccountListing _accounts;

    public UserDirectoryService(IAccountListing accounts)
    {
        _accounts = accounts;
    }

    public async Task<Result<PagedList<UserDto>, Error>> ListAsync(ListUsersQuery query, CancellationToken ct)
    {
        var validation = new ListUsersQueryValidator().Validate(query);
        if (!validation.IsValid)
        {
            return validation.ToList().First();
        }

        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        var page = await _accounts.ListAsync(search, query.Page, query.PageSize, ct);

        return new PagedList<UserDto>
        {
            Items = page.Items.Select(u => u.ToDto()).ToList(),
            TotalCount = page.TotalCount,
            Page = page.Page,
            PageSize = page.PageSize,
        };
    }

    public Task<long> CountAsync(CancellationToken ct) => _accounts.CountAsync(ct);
}
