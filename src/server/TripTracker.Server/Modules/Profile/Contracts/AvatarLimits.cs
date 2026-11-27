namespace TripTracker.Profile.Contracts;

/// <summary>Avatar size limits. Shared so the API layer and the module agree.</summary>
public static class AvatarLimits
{
    /// <summary>Largest accepted file: 2 MB.</summary>
    public const long MaxFileSizeBytes = 2L * 1024 * 1024;

    /// <summary>
    /// Largest request body: the file plus room for the multipart envelope. A file that is only slightly too large
    /// still reaches the module, which rejects it with a clear error.
    /// </summary>
    public const long MaxRequestBytes = MaxFileSizeBytes + 64 * 1024;
}
