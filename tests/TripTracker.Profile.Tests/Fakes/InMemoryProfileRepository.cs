using TripTracker.Profile.Domain;
using TripTracker.Profile.Persistence;

namespace TripTracker.Profile.Tests.Fakes;

/// <summary>
/// Keeps profiles and avatars in memory. The hooks let a test act as another request that changes the data between
/// the service's read and its write.
/// </summary>
internal sealed class InMemoryProfileRepository : IProfileRepository
{
    public Dictionary<Guid, UserProfile> Profiles { get; } = [];

    public Dictionary<Guid, Avatar> Avatars { get; } = [];

    public Action? BeforeAddProfile { get; set; }

    public Action? BeforeAddAvatar { get; set; }

    public Action? BeforeSaveAvatar { get; set; }

    /// <summary>When set, writing a profile fails the way a lost database connection would.</summary>
    public bool FailProfileWrites { get; set; }

    public Task<UserProfile?> GetProfileAsync(Guid userId, CancellationToken ct) =>
        Task.FromResult(Profiles.GetValueOrDefault(userId));

    public Task<bool> TryAddProfileAsync(UserProfile profile, CancellationToken ct)
    {
        ThrowIfProfileWritesFail();
        BeforeAddProfile?.Invoke();
        return Task.FromResult(Profiles.TryAdd(profile.UserId, profile));
    }

    public Task SaveProfileAsync(UserProfile profile, CancellationToken ct)
    {
        ThrowIfProfileWritesFail();
        return Task.CompletedTask;
    }

    public Task<bool> HasAvatarAsync(Guid userId, CancellationToken ct) => Task.FromResult(Avatars.ContainsKey(userId));

    public Task<Avatar?> GetAvatarAsync(Guid userId, CancellationToken ct) =>
        Task.FromResult(Avatars.GetValueOrDefault(userId));

    public Task<bool> TryAddAvatarAsync(Avatar avatar, CancellationToken ct)
    {
        BeforeAddAvatar?.Invoke();
        return Task.FromResult(Avatars.TryAdd(avatar.UserId, avatar));
    }

    public Task<bool> TrySaveAvatarAsync(Avatar avatar, CancellationToken ct)
    {
        BeforeSaveAvatar?.Invoke();
        return Task.FromResult(Avatars.ContainsKey(avatar.UserId));
    }

    public Task RemoveAvatarAsync(Guid userId, CancellationToken ct)
    {
        Avatars.Remove(userId);
        return Task.CompletedTask;
    }

    private void ThrowIfProfileWritesFail()
    {
        if (FailProfileWrites)
        {
            throw new InvalidOperationException("The database is not available.");
        }
    }
}
