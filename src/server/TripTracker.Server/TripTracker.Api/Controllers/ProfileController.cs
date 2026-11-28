using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TripTracker.Profile.Contracts;
using TripTracker.SharedKernel.TripTracker.Framework;
using TripTracker.SharedKernel.TripTracker.Framework.EndpointResults;
using TripTracker.SharedKernel.TripTracker.Profile;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace TripTracker.Api.Controllers;

/// <summary>Form fields of an avatar upload.</summary>
public sealed class UploadAvatarForm
{
    /// <summary>The image file (JPEG or PNG, up to 2 MB).</summary>
    public IFormFile? File { get; init; }
}

/// <summary>
/// HTTP endpoints for the signed-in user's own profile (FR-05). Maps requests to <see cref="IProfileService"/> and
/// returns its result. No route takes a user id, so nobody can reach another user's profile.
/// </summary>
public sealed class ProfileController : ApplicationController
{
    private readonly IProfileService _profiles;

    public ProfileController(IProfileService profiles)
    {
        _profiles = profiles;
    }

    /// <summary>Gets the name and bio, and tells whether there is an avatar.</summary>
    [HttpGet]
    [Authorize]
    public async Task<EndpointResult<ProfileDto>> Get(CancellationToken ct) =>
        await _profiles.GetAsync(ct);

    /// <summary>Changes the name and bio.</summary>
    [HttpPut]
    [Authorize]
    public async Task<EndpointResult<ProfileDto>> Update(
        [FromBody] UpdateProfileRequest request,
        CancellationToken ct) =>
        await _profiles.UpdateAsync(request, ct);

    /// <summary>Sets or replaces the avatar.</summary>
    [HttpPut("avatar")]
    [Authorize]
    [RequestSizeLimit(AvatarLimits.MaxRequestBytes)]
    [Consumes("multipart/form-data")]
    public async Task<EndpointResult<ProfileDto>> UploadAvatar([FromForm] UploadAvatarForm form, CancellationToken ct)
    {
        // A missing file is passed on as an empty one, so both get the same error. What the client says about the
        // file (its name and content type) is not passed on at all.
        await using var content = form.File?.OpenReadStream() ?? Stream.Null;
        return await _profiles.SetAvatarAsync(new AvatarUploadRequest(content, form.File?.Length ?? 0), ct);
    }

    /// <summary>Downloads the signed-in user's avatar.</summary>
    [HttpGet("avatar")]
    [Authorize]
    public async Task<IResult> GetAvatar(CancellationToken ct)
    {
        var avatar = await _profiles.GetAvatarAsync(ct);
        if (avatar.IsFailure)
        {
            return new ErrorsResult(avatar.Error);
        }

        // Uploaded files are untrusted: never let a browser guess a different type. "no-store" because every user has
        // the same URL, so a cached copy could be shown to the next person who signs in, or outlive a replacement.
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.CacheControl = "private, no-store";

        return Results.Bytes(avatar.Value.Content, avatar.Value.ContentType);
    }

    /// <summary>Removes the avatar. Succeeds when there is none.</summary>
    [HttpDelete("avatar")]
    [Authorize]
    public async Task<EndpointResult> RemoveAvatar(CancellationToken ct) =>
        await _profiles.RemoveAvatarAsync(ct);

    /// <summary>Gets the travel statistics. Distance and countries are <c>null</c> while they are unknown.</summary>
    [HttpGet("statistics")]
    [Authorize]
    public async Task<EndpointResult<ProfileStatisticsDto>> GetStatistics(CancellationToken ct) =>
        await _profiles.GetStatisticsAsync(ct);
}
