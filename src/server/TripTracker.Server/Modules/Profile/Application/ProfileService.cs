using CSharpFunctionalExtensions;
using TripTracker.Profile.Contracts;
using TripTracker.Profile.Domain;
using TripTracker.Profile.Persistence;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Core.Validation;
using TripTracker.SharedKernel.TripTracker.Profile;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Application;

/// <summary>Every operation works on the signed-in user's own data.</summary>
internal sealed class ProfileService : IProfileService
{
    // A second attempt is enough: it sees whatever the other request did during the first one.
    private const int AvatarAttempts = 2;

    private readonly IProfileRepository _repository;
    private readonly IProfileAccount _account;
    private readonly ITripCountSource _trips;
    private readonly ITravelStatisticsSource _travel;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _clock;

    public ProfileService(
        IProfileRepository repository,
        IProfileAccount account,
        ITripCountSource trips,
        ITravelStatisticsSource travel,
        ICurrentUser currentUser,
        TimeProvider clock)
    {
        _repository = repository;
        _account = account;
        _trips = trips;
        _travel = travel;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task<Result<ProfileDto, Error>> GetAsync(CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return ProfileErrors.NotAuthenticated();
        }

        var name = await _account.GetDisplayNameAsync(ct);
        if (name.IsFailure)
        {
            return name.Error;
        }

        var userId = _currentUser.UserId;
        var profile = await _repository.GetProfileAsync(userId, ct);
        var hasAvatar = await _repository.HasAvatarAsync(userId, ct);
        return profile.ToDto(userId, name.Value, hasAvatar);
    }

    public async Task<Result<ProfileDto, Error>> UpdateAsync(UpdateProfileRequest request, CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return ProfileErrors.NotAuthenticated();
        }

        var validation = new UpdateProfileRequestValidator().Validate(request);
        if (!validation.IsValid)
        {
            return validation.ToList().First();
        }

        // The name and the bio are stored by different modules, with no common transaction. The bio is already known
        // to be valid, so the name goes first: if it is rejected, nothing has changed. If saving the bio then fails,
        // the name stays changed, and sending the same request again completes the update.
        var name = await _account.ChangeDisplayNameAsync(request.DisplayName, ct);
        if (name.IsFailure)
        {
            return name.Error;
        }

        var userId = _currentUser.UserId;
        var saved = await SaveBioAsync(userId, request.Bio, ct);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        var hasAvatar = await _repository.HasAvatarAsync(userId, ct);
        return saved.Value.ToDto(userId, name.Value, hasAvatar);
    }

    public async Task<Result<ProfileDto, Error>> SetAvatarAsync(AvatarUploadRequest request, CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return ProfileErrors.NotAuthenticated();
        }

        var validation = new AvatarUploadRequestValidator().Validate(request);
        if (!validation.IsValid)
        {
            return validation.ToList().First();
        }

        // The declared length is not trusted: the stream is read with a hard cap.
        var content = await ReadAtMostAsync(request.Content, AvatarLimits.MaxFileSizeBytes, ct);
        if (content is null)
        {
            return ProfileErrors.AvatarTooLarge();
        }

        // Checked before anything is stored, so that a deleted account leaves no data behind.
        var name = await _account.GetDisplayNameAsync(ct);
        if (name.IsFailure)
        {
            return name.Error;
        }

        var userId = _currentUser.UserId;
        var saved = await SaveAvatarAsync(userId, content, ct);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        var profile = await _repository.GetProfileAsync(userId, ct);
        return profile.ToDto(userId, name.Value, hasAvatar: true);
    }

    public async Task<Result<AvatarContent, Error>> GetAvatarAsync(CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return ProfileErrors.NotAuthenticated();
        }

        var avatar = await _repository.GetAvatarAsync(_currentUser.UserId, ct);
        if (avatar is null)
        {
            return ProfileErrors.AvatarNotFound();
        }

        return new AvatarContent(avatar.Content, avatar.ContentType);
    }

    public async Task<UnitResult<Error>> RemoveAvatarAsync(CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return ProfileErrors.NotAuthenticated();
        }

        await _repository.RemoveAvatarAsync(_currentUser.UserId, ct);
        return UnitResult.Success<Error>();
    }

    public async Task<Result<ProfileStatisticsDto, Error>> GetStatisticsAsync(CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return ProfileErrors.NotAuthenticated();
        }

        var trips = await _trips.CountOwnTripsAsync(ct);
        if (trips.IsFailure)
        {
            return trips.Error;
        }

        var travel = await _travel.GetOwnAsync(ct);
        if (travel.IsFailure)
        {
            return travel.Error;
        }

        return new ProfileStatisticsDto(trips.Value, travel.Value.CountriesVisited, travel.Value.DistanceKm);
    }

    private async Task<Result<UserProfile, Error>> SaveBioAsync(Guid userId, string? bio, CancellationToken ct)
    {
        var now = _clock.GetUtcNow();
        var profile = await _repository.GetProfileAsync(userId, ct);
        if (profile is null)
        {
            var created = UserProfile.Create(userId, bio, now);
            if (created.IsFailure || await _repository.TryAddProfileAsync(created.Value, ct))
            {
                return created;
            }

            // Another request created the profile a moment ago, so change that one. A profile is never removed.
            profile = await _repository.GetProfileAsync(userId, ct)
                ?? throw new InvalidOperationException("A profile could be neither added nor read.");
        }

        var changed = profile.ChangeBio(bio, now);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await _repository.SaveProfileAsync(profile, ct);
        return profile;
    }

    private async Task<UnitResult<Error>> SaveAvatarAsync(Guid userId, byte[] content, CancellationToken ct)
    {
        var now = _clock.GetUtcNow();
        for (var attempt = 1; attempt <= AvatarAttempts; attempt++)
        {
            var avatar = await _repository.GetAvatarAsync(userId, ct);
            if (avatar is null)
            {
                var created = Avatar.Create(userId, content, now);
                if (created.IsFailure)
                {
                    return created.Error;
                }

                if (await _repository.TryAddAvatarAsync(created.Value, ct))
                {
                    return UnitResult.Success<Error>();
                }
            }
            else
            {
                var replaced = avatar.Replace(content, now);
                if (replaced.IsFailure)
                {
                    return replaced;
                }

                if (await _repository.TrySaveAvatarAsync(avatar, ct))
                {
                    return UnitResult.Success<Error>();
                }
            }
        }

        return ProfileErrors.AvatarChangedConcurrently();
    }

    private static async Task<byte[]?> ReadAtMostAsync(Stream stream, long maxBytes, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}
