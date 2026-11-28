using System.Text;

namespace TripTracker.Profile.Tests.Fakes;

/// <summary>
/// Files that start the way each format does. The module looks only at the signature, so no real image is needed.
/// </summary>
internal static class TestImages
{
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF, 0xE0];

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static byte[] Jpeg(int length = 64) => WithSignature(JpegSignature, length);

    public static byte[] Png(int length = 64) => WithSignature(PngSignature, length);

    /// <summary>A file that is not an accepted avatar, by a short name of what it is.</summary>
    public static byte[] NotAccepted(string kind) =>
        kind switch
        {
            "gif" => Text("GIF89a trailing bytes"),
            "webp" => Text("RIFF$\0\0\0WEBPVP8 "),
            "svg" => Text("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"),
            "xml" => Text("<?xml version=\"1.0\"?><svg/>"),
            "bmp" => Text("BM trailing bytes"),
            "heic" => Text("\0\0\0\u0018ftypheic\0\0\0\0"),
            "html" => Text("<!doctype html><script>alert(1)</script>"),
            "truncated-jpeg" => [0xFF, 0xD8],
            "truncated-png" => PngSignature[..7],
            "signature-not-at-start" => [0x00, .. JpegSignature],
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind of file."),
        };

    private static byte[] Text(string value) => Encoding.ASCII.GetBytes(value);

    private static byte[] WithSignature(byte[] signature, int length)
    {
        var file = new byte[length];
        for (var i = 0; i < length; i++)
        {
            file[i] = i < signature.Length ? signature[i] : (byte)(i % 251);
        }

        return file;
    }
}
