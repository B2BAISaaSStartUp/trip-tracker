using CSharpFunctionalExtensions;
using TripTracker.Administration.Contracts;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Administration.Tests.Fakes;

internal sealed class FakeStorageStatisticsSource : IStorageStatisticsSource
{
    public Result<long, Error> Bytes { get; set; } = 0L;

    public Task<Result<long, Error>> GetStorageBytesAsync(CancellationToken ct) => Task.FromResult(Bytes);
}
