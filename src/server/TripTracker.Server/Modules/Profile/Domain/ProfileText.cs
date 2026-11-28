namespace TripTracker.Profile.Domain;

/// <summary>
/// Which characters the profile's texts may contain. Control characters are refused: PostgreSQL cannot even store
/// the NUL character.
/// </summary>
internal static class ProfileText
{
    /// <summary>A name is one line, so no control character is allowed in it.</summary>
    public static bool IsAllowedInName(string? value) => value is null || !value.Any(char.IsControl);

    /// <summary>A bio may have several lines, so tabs and line breaks are allowed.</summary>
    public static bool IsAllowedInBio(string? value) =>
        value is null || !value.Any(c => char.IsControl(c) && c is not ('\t' or '\n' or '\r'));
}
