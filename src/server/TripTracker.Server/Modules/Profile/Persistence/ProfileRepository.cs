using Microsoft.EntityFrameworkCore;
using Npgsql;
using TripTracker.Profile.Domain;

namespace TripTracker.Profile.Persistence;

/// <summary>EF Core implementation of <see cref="IProfileRepository"/>.</summary>
internal sealed class ProfileRepository : IProfileRepository
{
    private readonly ProfileDbContext _db;

    public ProfileRepository(ProfileDbContext db)
    {
        _db = db;
    }

    public async Task<UserProfile?> GetProfileAsync(Guid userId, CancellationToken ct) =>
        await _db.Profiles.FindAsync([userId], ct);

    public Task<bool> TryAddProfileAsync(UserProfile profile, CancellationToken ct)
    {
        _db.Profiles.Add(profile);
        return TryInsertAsync(ct);
    }

    public Task SaveProfileAsync(UserProfile profile, CancellationToken ct) => _db.SaveChangesAsync(ct);

    public Task<bool> HasAvatarAsync(Guid userId, CancellationToken ct) =>
        _db.Avatars.AnyAsync(a => a.UserId == userId, ct);

    public async Task<Avatar?> GetAvatarAsync(Guid userId, CancellationToken ct) =>
        await _db.Avatars.FindAsync([userId], ct);

    public Task<bool> TryAddAvatarAsync(Avatar avatar, CancellationToken ct)
    {
        _db.Avatars.Add(avatar);
        return TryInsertAsync(ct);
    }

    public Task<bool> TrySaveAvatarAsync(Avatar avatar, CancellationToken ct) => TryChangeExistingAsync(ct);

    public async Task RemoveAvatarAsync(Guid userId, CancellationToken ct)
    {
        var avatar = await _db.Avatars.FindAsync([userId], ct);
        if (avatar is null)
        {
            return;
        }

        _db.Avatars.Remove(avatar);

        // A failure means another request removed it first, which is what was asked for.
        await TryChangeExistingAsync(ct);
    }

    private async Task<bool> TryInsertAsync(CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException e) when (IsUniqueViolation(e))
        {
            // Forget the failed insert, so that the next read goes to the database.
            _db.ChangeTracker.Clear();
            return false;
        }
    }

    private async Task<bool> TryChangeExistingAsync(CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            // The row is gone. Forget it, so that the next read goes to the database.
            _db.ChangeTracker.Clear();
            return false;
        }
    }

    private static bool IsUniqueViolation(DbUpdateException e) =>
        e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
