namespace TripTracker.Web.Models;

/// <summary>
/// The thumbnail of a photo, ready to be used as the <c>src</c> of an image. The bytes come from the API with the
/// access token in a header, which an image element cannot send, so they are carried in the address itself.
/// </summary>
/// <param name="DataUrl">A <c>data:</c> address of the image, for example <c>data:image/jpeg;base64,...</c>.</param>
public sealed record PhotoThumbnail(string DataUrl)
{
    /// <summary>
    /// The most bytes of one thumbnail the client accepts. The API makes thumbnails of at most 400 px on the longest
    /// side, so anything larger is not a thumbnail.
    /// </summary>
    public const int MaxBytes = 512 * 1024;

    /// <summary>
    /// The only image types the client turns into an address. The type comes from the server and goes into the
    /// address as it is, so a type that can carry script, such as SVG, must never get through.
    /// </summary>
    public static IReadOnlyList<string> AllowedMediaTypes { get; } = ["image/jpeg", "image/png"];
}
