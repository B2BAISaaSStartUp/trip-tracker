namespace TripTracker.Profile.Contracts;

/// <summary>An avatar ready to be sent to the client.</summary>
/// <param name="Content">The stored bytes.</param>
/// <param name="ContentType">The type detected from the bytes: image/jpeg or image/png.</param>
public sealed record AvatarContent(byte[] Content, string ContentType);
