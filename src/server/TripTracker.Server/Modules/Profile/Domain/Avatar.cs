using CSharpFunctionalExtensions;
using TripTracker.Profile.Contracts;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Domain;

/// <summary>
/// A user's avatar: at most 2 MB of JPEG or PNG. The file is stored as uploaded, including any EXIF metadata, so it
/// must be cleaned before anyone but the owner may download it. Always created through <see cref="Create"/>.
/// </summary>
internal sealed class Avatar
{
    /// <summary>Longest content type stored.</summary>
    public const int ContentTypeMaxLength = 16;

    // Required by EF Core.
    private Avatar()
    {
        Content = null!;
        ContentType = null!;
    }

    private Avatar(Guid userId, byte[] content, string contentType, DateTimeOffset now)
    {
        UserId = userId;
        Content = content;
        ContentType = contentType;
        UpdatedAt = now;
    }

    public Guid UserId { get; private set; }

    public byte[] Content { get; private set; }

    /// <summary>Detected from <see cref="Content"/>.</summary>
    public string ContentType { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Creates an avatar, or returns the first validation error.</summary>
    public static Result<Avatar, Error> Create(Guid userId, byte[] content, DateTimeOffset now)
    {
        if (userId == Guid.Empty)
        {
            return Errors.Validation.ValueIsRequired("UserId");
        }

        var contentType = Inspect(content);
        if (contentType.IsFailure)
        {
            return contentType.Error;
        }

        return new Avatar(userId, content, contentType.Value, now);
    }

    /// <summary>Replaces the image. A rejected file leaves the old one in place.</summary>
    public UnitResult<Error> Replace(byte[] content, DateTimeOffset now)
    {
        var contentType = Inspect(content);
        if (contentType.IsFailure)
        {
            return contentType.Error;
        }

        Content = content;
        ContentType = contentType.Value;
        UpdatedAt = now;
        return UnitResult.Success<Error>();
    }

    private static Result<string, Error> Inspect(byte[] content)
    {
        if (content.Length == 0)
        {
            return ProfileErrors.AvatarRequired();
        }

        if (content.Length > AvatarLimits.MaxFileSizeBytes)
        {
            return ProfileErrors.AvatarTooLarge();
        }

        var contentType = AvatarFormat.DetectContentType(content);
        if (contentType is null)
        {
            return ProfileErrors.AvatarUnsupportedFormat();
        }

        return contentType;
    }
}
