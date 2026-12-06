using TripTracker.SharedKernel.TripTracker.Photos;
using TripTracker.Web.Models;

namespace TripTracker.Web.Tests.Fakes;

/// <summary>Photos as the API lists them.</summary>
internal static class TestPhotos
{
    /// <summary>The trip the photos belong to, unless a test says otherwise.</summary>
    public static readonly Guid TripId = Guid.Parse("3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01");

    /// <summary>A thumbnail that is told apart from the others by the photo it belongs to.</summary>
    public static PhotoThumbnail Thumbnail(Guid photoId) => new($"data:image/png;base64,{photoId:N}");

    /// <summary>
    /// A photo. Without coordinates and a marker it is one that only belongs to the gallery, which is also how
    /// everyone but the uploader sees every photo.
    /// </summary>
    public static PhotoDto Photo(
        string fileName = "IMG_0001.jpg",
        Guid? markerId = null,
        double? latitude = null,
        double? longitude = null,
        bool hasThumbnail = true,
        string contentType = "image/jpeg") => new(
        Guid.NewGuid(),
        TripId,
        markerId,
        fileName,
        contentType,
        2_400_000,
        hasThumbnail ? 4000 : null,
        hasThumbnail ? 3000 : null,
        latitude,
        longitude,
        latitude is null ? null : new DateTimeOffset(2026, 7, 2, 10, 15, 0, TimeSpan.Zero),
        hasThumbnail,
        new DateTimeOffset(2026, 7, 3, 8, 0, 0, TimeSpan.Zero));
}
