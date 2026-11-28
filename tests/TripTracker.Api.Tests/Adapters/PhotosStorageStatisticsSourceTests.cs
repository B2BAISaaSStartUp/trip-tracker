using TripTracker.Api.Adapters;
using TripTracker.Photos.Contracts;

namespace TripTracker.Api.Tests.Adapters;

public class PhotosStorageStatisticsSourceTests
{
    [Theory]
    [InlineData(0L)]
    [InlineData(5L * 1024 * 1024 * 1024)]
    public async Task GetStorageBytes_ReturnsThePhotosTotal(long total)
    {
        var photos = new FakePhotoStorageUsage { Total = total };
        using var cancellation = new CancellationTokenSource();

        var result = await new PhotosStorageStatisticsSource(photos).GetStorageBytesAsync(cancellation.Token);

        Assert.Equal(total, result.Value);
        Assert.Equal(cancellation.Token, photos.ReceivedToken);
    }

    private sealed class FakePhotoStorageUsage : IPhotoStorageUsage
    {
        public long Total { get; init; }

        public CancellationToken ReceivedToken { get; private set; }

        public Task<long> GetTotalOriginalBytesAsync(CancellationToken ct)
        {
            ReceivedToken = ct;
            return Task.FromResult(Total);
        }
    }
}
