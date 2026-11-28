namespace TripTracker.Profile.Contracts;

/// <summary>
/// An avatar file to store. There is deliberately no file name or content type: the format is detected from the bytes.
/// </summary>
/// <param name="Content">The file. The caller disposes it.</param>
/// <param name="Length">Declared size in bytes, checked before the file is read.</param>
public sealed record AvatarUploadRequest(Stream Content, long Length);
