namespace TripTracker.Profile.Domain;

/// <summary>Checks that apply to any text a user types into the profile.</summary>
internal static class ProfileText
{
    /// <summary>PostgreSQL cannot store the NUL character, so it has to be refused before saving.</summary>
    public static bool CanBeStored(string? value) => value is null || !value.Contains('\0');
}
