using TripTracker.Photos.Application;
using TripTracker.Photos.Contracts;
using TripTracker.Photos.Tests.Fakes;

namespace TripTracker.Photos.Tests.Application;

public class PhotoStorageUsageTests
{
    private readonly PhotosTestBed _bed = new();

    private IPhotoStorageUsage Usage => new PhotoStorageUsageService(_bed.Repository);

    private Task<long> TotalAsync() => Usage.GetTotalOriginalBytesAsync(CancellationToken.None);

    [Fact]
    public async Task Total_WithoutPhotos_IsZero()
    {
        Assert.Equal(0, await TotalAsync());
    }

    [Fact]
    public async Task Total_CountsEveryUserAndTrip()
    {
        _bed.Seed(sizeBytes: 100);
        _bed.Seed(sizeBytes: 200, ownerId: PhotosTestBed.Stranger);
        _bed.Seed(sizeBytes: 300, tripId: PhotosTestBed.OtherTrip);

        Assert.Equal(600, await TotalAsync());
    }

    [Fact]
    public async Task Total_CountsTheUploadedOriginals_NotTheThumbnails()
    {
        var jpeg = TestImages.Jpeg(1000, 500);
        var png = TestImages.Png(800, 600);

        await _bed.UploadAsync(jpeg);
        await _bed.UploadAsync(png, fileName: "map.png");

        // The storage also holds two thumbnails, which must not count.
        Assert.Equal(4, _bed.Store.Keys.Count);
        Assert.Equal(jpeg.Length + png.Length, await TotalAsync());
    }

    [Fact]
    public async Task Total_DropsWhenAPhotoOrATripsPhotosAreDeleted()
    {
        var first = await _bed.UploadAsync(TestImages.Jpeg());
        var other = TestImages.Png();
        await _bed.UploadAsync(other, fileName: "map.png", tripId: PhotosTestBed.OtherTrip);

        await _bed.Service.DeleteAsync(PhotosTestBed.Trip, first.Value.Id, CancellationToken.None);
        Assert.Equal(other.Length, await TotalAsync());

        await _bed.Service.DeleteAllForTripAsync(PhotosTestBed.OtherTrip, CancellationToken.None);
        Assert.Equal(0, await TotalAsync());
    }
}
