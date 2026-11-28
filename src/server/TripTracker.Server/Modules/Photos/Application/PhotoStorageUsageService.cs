using TripTracker.Photos.Contracts;
using TripTracker.Photos.Persistence;

namespace TripTracker.Photos.Application;

internal sealed class PhotoStorageUsageService : IPhotoStorageUsage
{
    private readonly IPhotoRepository _repository;

    public PhotoStorageUsageService(IPhotoRepository repository)
    {
        _repository = repository;
    }

    public Task<long> GetTotalOriginalBytesAsync(CancellationToken ct) => _repository.SumSizeAsync(ct);
}
