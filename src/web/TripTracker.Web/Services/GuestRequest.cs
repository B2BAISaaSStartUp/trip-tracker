namespace TripTracker.Web.Services;

/// <summary>
/// Marks a request that goes out as a guest's even when somebody is signed in in this browser: without the access
/// token, and without ending the session whatever the answer is.
/// </summary>
public static class GuestRequest
{
    /// <summary>The request option that carries the mark; read by <see cref="BearerTokenHandler"/>.</summary>
    public static HttpRequestOptionsKey<bool> Mark { get; } = new("TripTracker.Guest");
}
