using CSharpFunctionalExtensions;
using TripTracker.Administration.Contracts;
using TripTracker.Photos.Contracts;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Api.Adapters;

/// <summary>
/// Gives Administration the storage taken by photos (FR-21). It lives in the API project, which already knows both
/// modules, so Administration does not have to depend on Photos.
/// </summary>
public sealed class PhotosStorageStatisticsSource : IStorageStatisticsSource
{
    private readonly IPhotoStorageUsage _photos;

    public PhotosStorageStatisticsSource(IPhotoStorageUsage photos)
    {
        _photos = photos;
    }

    public async Task<Result<long, Error>> GetStorageBytesAsync(CancellationToken ct) =>
        await _photos.GetTotalOriginalBytesAsync(ct);
}
