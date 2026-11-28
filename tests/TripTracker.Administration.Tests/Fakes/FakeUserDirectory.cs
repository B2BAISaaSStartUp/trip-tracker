using CSharpFunctionalExtensions;
using TripTracker.Identity.Contracts;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Administration.Tests.Fakes;

/// <summary>Records what it was asked and answers what the test prepared.</summary>
internal sealed class FakeUserDirectory : IUserDirectory
{
    public Result<PagedList<UserDto>, Error> Page { get; set; } = new PagedList<UserDto>();

    public long Count { get; set; }

    public List<ListUsersQuery> Queries { get; } = [];

    public int CountCalls { get; private set; }

    public Task<Result<PagedList<UserDto>, Error>> ListAsync(ListUsersQuery query, CancellationToken ct)
    {
        Queries.Add(query);
        return Task.FromResult(Page);
    }

    public Task<long> CountAsync(CancellationToken ct)
    {
        CountCalls++;
        return Task.FromResult(Count);
    }
}
