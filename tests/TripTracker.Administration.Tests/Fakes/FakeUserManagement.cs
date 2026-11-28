using CSharpFunctionalExtensions;
using TripTracker.Identity.Contracts;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Administration.Tests.Fakes;

/// <summary>Records what it was asked and answers what the test prepared.</summary>
internal sealed class FakeUserManagement : IUserManagement
{
    public UnitResult<Error> Answer { get; set; } = UnitResult.Success<Error>();

    public List<Guid> Blocked { get; } = [];

    public List<Guid> Unblocked { get; } = [];

    public Task<Result<UserDto, Error>> GetByIdAsync(Guid userId, CancellationToken ct) =>
        throw new NotSupportedException("Administration does not read single accounts.");

    public Task<UnitResult<Error>> BlockAsync(Guid userId, CancellationToken ct)
    {
        Blocked.Add(userId);
        return Task.FromResult(Answer);
    }

    public Task<UnitResult<Error>> UnblockAsync(Guid userId, CancellationToken ct)
    {
        Unblocked.Add(userId);
        return Task.FromResult(Answer);
    }
}
