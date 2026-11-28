using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using TripTracker.Profile.Domain;
using TripTracker.Profile.Persistence;
using TripTracker.Profile.Tests.Fakes;

namespace TripTracker.Profile.Tests.Persistence;

/// <summary>
/// Mapping and repository behaviour on the EF Core in-memory provider. Each helper context is a separate "request"
/// against the same database.
/// </summary>
public class ProfileDbContextTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly string _database = Guid.NewGuid().ToString();
    private readonly Guid _userId = Guid.NewGuid();

    private ProfileDbContext NewContext(IInterceptor? interceptor = null)
    {
        var options = new DbContextOptionsBuilder<ProfileDbContext>().UseInMemoryDatabase(_database);
        if (interceptor is not null)
        {
            options.AddInterceptors(interceptor);
        }

        return new ProfileDbContext(options.Options);
    }

    private ProfileRepository NewRepository() => new(NewContext());

    private UserProfile Profile(string? bio = "Bio") => UserProfile.Create(_userId, bio, Now).Value;

    private Avatar JpegAvatar() => Avatar.Create(_userId, TestImages.Jpeg(), Now).Value;

    [Fact]
    public void Model_UsesItsOwnSchema_OneRowPerUser()
    {
        // The Npgsql provider builds the model without connecting, so the relational names can be checked.
        var options = new DbContextOptionsBuilder<ProfileDbContext>()
            .UseNpgsql("Host=localhost;Database=offline")
            .Options;
        using var db = new ProfileDbContext(options);

        var profiles = db.Model.FindEntityType(typeof(UserProfile))!;
        var avatars = db.Model.FindEntityType(typeof(Avatar))!;

        Assert.Equal(("profile", "profiles"), (profiles.GetSchema(), profiles.GetTableName()));
        Assert.Equal(("profile", "avatars"), (avatars.GetSchema(), avatars.GetTableName()));
        Assert.Equal([nameof(UserProfile.UserId)], profiles.FindPrimaryKey()!.Properties.Select(p => p.Name));
        Assert.Equal([nameof(Avatar.UserId)], avatars.FindPrimaryKey()!.Properties.Select(p => p.Name));
        Assert.Equal(UserProfile.BioMaxLength, profiles.FindProperty(nameof(UserProfile.Bio))!.GetMaxLength());
        Assert.True(profiles.FindProperty(nameof(UserProfile.Bio))!.IsNullable);
        Assert.Equal("bytea", avatars.FindProperty(nameof(Avatar.Content))!.GetColumnType());
        Assert.False(avatars.FindProperty(nameof(Avatar.Content))!.IsNullable);
        Assert.Equal(
            Avatar.ContentTypeMaxLength,
            avatars.FindProperty(nameof(Avatar.ContentType))!.GetMaxLength());
    }

    [Fact]
    public async Task Profile_IsSavedAndReadBack()
    {
        Assert.True(await NewRepository().TryAddProfileAsync(Profile("Likes mountains"), CancellationToken.None));

        var stored = await NewRepository().GetProfileAsync(_userId, CancellationToken.None);

        Assert.NotNull(stored);
        Assert.Equal("Likes mountains", stored.Bio);
        Assert.Equal(Now, stored.UpdatedAt);
    }

    [Fact]
    public async Task Profile_ChangesAreSaved()
    {
        await NewRepository().TryAddProfileAsync(Profile(), CancellationToken.None);
        var repository = NewRepository();
        var profile = (await repository.GetProfileAsync(_userId, CancellationToken.None))!;

        profile.ChangeBio(null, Now.AddHours(1));
        await repository.SaveProfileAsync(profile, CancellationToken.None);

        var stored = (await NewRepository().GetProfileAsync(_userId, CancellationToken.None))!;
        Assert.Null(stored.Bio);
        Assert.Equal(Now.AddHours(1), stored.UpdatedAt);
    }

    [Fact]
    public async Task Avatar_IsSavedReplacedAndRemoved()
    {
        var first = JpegAvatar();
        Assert.True(await NewRepository().TryAddAvatarAsync(first, CancellationToken.None));
        Assert.True(await NewRepository().HasAvatarAsync(_userId, CancellationToken.None));

        var repository = NewRepository();
        var loaded = (await repository.GetAvatarAsync(_userId, CancellationToken.None))!;
        Assert.Equal(first.Content, loaded.Content);
        var png = TestImages.Png(300);
        loaded.Replace(png, Now.AddHours(1));
        Assert.True(await repository.TrySaveAvatarAsync(loaded, CancellationToken.None));

        var replaced = (await NewRepository().GetAvatarAsync(_userId, CancellationToken.None))!;
        Assert.Equal(png, replaced.Content);
        Assert.Equal("image/png", replaced.ContentType);

        await NewRepository().RemoveAvatarAsync(_userId, CancellationToken.None);

        Assert.False(await NewRepository().HasAvatarAsync(_userId, CancellationToken.None));
        Assert.Null(await NewRepository().GetAvatarAsync(_userId, CancellationToken.None));
    }

    [Fact]
    public async Task Queries_AreLimitedToTheGivenUser()
    {
        await NewRepository().TryAddProfileAsync(Profile(), CancellationToken.None);
        await NewRepository().TryAddAvatarAsync(JpegAvatar(), CancellationToken.None);
        var stranger = Guid.NewGuid();

        await NewRepository().RemoveAvatarAsync(stranger, CancellationToken.None);

        Assert.Null(await NewRepository().GetProfileAsync(stranger, CancellationToken.None));
        Assert.Null(await NewRepository().GetAvatarAsync(stranger, CancellationToken.None));
        Assert.False(await NewRepository().HasAvatarAsync(stranger, CancellationToken.None));
        Assert.True(await NewRepository().HasAvatarAsync(_userId, CancellationToken.None));
    }

    [Fact]
    public async Task TrySaveAvatar_WhenItWasRemovedMeanwhile_ReturnsFalse_AndForgetsIt()
    {
        await NewRepository().TryAddAvatarAsync(JpegAvatar(), CancellationToken.None);
        var repository = NewRepository();
        var loaded = (await repository.GetAvatarAsync(_userId, CancellationToken.None))!;
        await NewRepository().RemoveAvatarAsync(_userId, CancellationToken.None);

        loaded.Replace(TestImages.Png(), Now.AddHours(1));
        var saved = await repository.TrySaveAvatarAsync(loaded, CancellationToken.None);

        Assert.False(saved);
        Assert.Null(await repository.GetAvatarAsync(_userId, CancellationToken.None));
    }

    [Fact]
    public async Task RemoveAvatar_WhenAnotherRequestRemovedItFirst_Succeeds()
    {
        await NewRepository().TryAddAvatarAsync(JpegAvatar(), CancellationToken.None);
        var repository = NewRepository();
        await repository.GetAvatarAsync(_userId, CancellationToken.None);
        await NewRepository().RemoveAvatarAsync(_userId, CancellationToken.None);

        await repository.RemoveAvatarAsync(_userId, CancellationToken.None);

        Assert.False(await repository.HasAvatarAsync(_userId, CancellationToken.None));
    }

    // The in-memory provider does not report a duplicate key the way PostgreSQL does, so the failure is injected.
    [Fact]
    public async Task TryAdd_WhenPostgreSqlReportsADuplicate_ReturnsFalse_AndForgetsTheFailedInsert()
    {
        using var db = NewContext(new FailingSave(PostgresErrorCodes.UniqueViolation));
        var repository = new ProfileRepository(db);

        Assert.False(await repository.TryAddProfileAsync(Profile(), CancellationToken.None));
        Assert.Empty(db.ChangeTracker.Entries());
        Assert.False(await repository.TryAddAvatarAsync(JpegAvatar(), CancellationToken.None));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task TryAdd_WhenSavingFailsForAnotherReason_Throws()
    {
        using var db = NewContext(new FailingSave(PostgresErrorCodes.NotNullViolation));
        var repository = new ProfileRepository(db);

        await Assert.ThrowsAsync<DbUpdateException>(
            () => repository.TryAddProfileAsync(Profile(), CancellationToken.None));
    }

    private sealed class FailingSave : SaveChangesInterceptor
    {
        private readonly string _sqlState;

        public FailingSave(string sqlState)
        {
            _sqlState = sqlState;
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            throw new DbUpdateException(
                "Saving failed.",
                new PostgresException("failure", "ERROR", "ERROR", _sqlState));
    }
}
