namespace TripTracker.Profile.Domain;

/// <summary>Recognises an accepted avatar format from the first bytes of a file, never from what the client declared.</summary>
internal static class AvatarFormat
{
    public const string Jpeg = "image/jpeg";
    public const string Png = "image/png";

    private static ReadOnlySpan<byte> JpegSignature => new byte[] { 0xFF, 0xD8, 0xFF };

    private static ReadOnlySpan<byte> PngSignature => new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    /// <summary>Returns the MIME type of a JPEG or PNG file, or <c>null</c> for anything else.</summary>
    public static string? DetectContentType(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith(JpegSignature))
        {
            return Jpeg;
        }

        return content.StartsWith(PngSignature) ? Png : null;
    }
}
