using TripTracker.Profile.Domain;
using TripTracker.Profile.Tests.Fakes;
using TripTracker.SharedKernel.TripTracker.Profile;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Tests.Application;

public class ProfileServiceTests
{
    private readonly ProfileTestBed _bed = new();

    [Fact]
    public async Task Get_ForAUserWhoSavedNothing_ReturnsTheNameOnly()
    {
        var result = await _bed.GetAsync();

        Assert.Equal(new ProfileDto(_bed.Ann, "Ann", Bio: null, HasAvatar: false), result.Value);
        Assert.Empty(_bed.Repository.Profiles);
    }

    [Fact]
    public async Task Get_ReturnsTheSavedBio_AndWhetherThereIsAnAvatar()
    {
        await _bed.UpdateAsync("Ann", "Likes mountains");
        await _bed.SetAvatarAsync(TestImages.Jpeg());

        var result = await _bed.GetAsync();

        Assert.Equal(new ProfileDto(_bed.Ann, "Ann", "Likes mountains", HasAvatar: true), result.Value);
    }

    [Fact]
    public async Task Get_WhenTheAccountNoLongerExists_IsNotFound()
    {
        _bed.Account.Names.Remove(_bed.Ann);

        var result = await _bed.GetAsync();

        ErrorAssert.Fails(result, ErrorType.NOT_FOUND, "auth.user.not.found");
    }

    [Fact]
    public async Task EveryOperation_WhenSignedOut_IsUnauthorized_AndTouchesNothing()
    {
        _bed.User.SignOut();

        ErrorAssert.Fails(await _bed.GetAsync(), ErrorType.UNAUTHORIZED, "profile.user.not.authenticated");
        ErrorAssert.Fails(await _bed.UpdateAsync("New", "Bio"), ErrorType.UNAUTHORIZED);
        ErrorAssert.Fails(await _bed.SetAvatarAsync(TestImages.Jpeg()), ErrorType.UNAUTHORIZED);
        ErrorAssert.Fails(await _bed.GetAvatarAsync(), ErrorType.UNAUTHORIZED);
        ErrorAssert.Fails(await _bed.RemoveAvatarAsync(), ErrorType.UNAUTHORIZED);
        ErrorAssert.Fails(await _bed.GetStatisticsAsync(), ErrorType.UNAUTHORIZED);
        Assert.Equal(0, _bed.Account.ReadCalls);
        Assert.Empty(_bed.Account.RenameCalls);
        Assert.Empty(_bed.Repository.Profiles);
        Assert.Empty(_bed.Repository.Avatars);
    }

    [Fact]
    public async Task Update_SavesTheNameAndTheBio()
    {
        var result = await _bed.UpdateAsync("  Anna  ", "  Likes mountains  ");

        Assert.Equal(new ProfileDto(_bed.Ann, "Anna", "Likes mountains", HasAvatar: false), result.Value);
        Assert.Equal("Anna", _bed.Account.Names[_bed.Ann]);
        var stored = _bed.Repository.Profiles[_bed.Ann];
        Assert.Equal("Likes mountains", stored.Bio);
        Assert.Equal(_bed.Clock.GetUtcNow(), stored.UpdatedAt);
    }

    [Fact]
    public async Task Update_Again_ChangesTheSameProfile()
    {
        await _bed.UpdateAsync("Ann", "First");
        _bed.Clock.Advance(TimeSpan.FromHours(1));

        var result = await _bed.UpdateAsync("Ann", "Second");

        Assert.Equal("Second", result.Value.Bio);
        var stored = Assert.Single(_bed.Repository.Profiles).Value;
        Assert.Equal("Second", stored.Bio);
        Assert.Equal(_bed.Clock.GetUtcNow(), stored.UpdatedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Update_WithABlankBio_RemovesIt(string? bio)
    {
        await _bed.UpdateAsync("Ann", "Something");

        var result = await _bed.UpdateAsync("Ann", bio);

        Assert.Null(result.Value.Bio);
        Assert.Null(_bed.Repository.Profiles[_bed.Ann].Bio);
    }

    [Fact]
    public async Task Update_KeepsAMultiLineBio()
    {
        var result = await _bed.UpdateAsync("Ann", "First line\r\nSecond\tline");

        Assert.Equal("First line\r\nSecond\tline", result.Value.Bio);
    }

    [Fact]
    public async Task Update_ReportsTheAvatar()
    {
        await _bed.SetAvatarAsync(TestImages.Png());

        var result = await _bed.UpdateAsync("Ann", "Bio");

        Assert.True(result.Value.HasAvatar);
    }

    [Theory]
    [InlineData("too-long", "value.too.long")]
    [InlineData("nul", "profile.text.invalid")]
    [InlineData("escape", "profile.text.invalid")]
    public async Task Update_WithAnInvalidBio_ChangesNothing_NotEvenTheName(string problem, string code)
    {
        var bio = problem switch
        {
            "too-long" => new string('b', UserProfile.BioMaxLength + 1),
            "nul" => "a\0b",
            _ => "a\u001Bb",
        };

        var result = await _bed.UpdateAsync("Anna", bio);

        ErrorAssert.Fails(result, ErrorType.VALIDATION, code);
        Assert.Equal("Bio", result.Error.InvalidField);
        Assert.Empty(_bed.Account.RenameCalls);
        Assert.Empty(_bed.Repository.Profiles);
    }

    [Theory]
    [InlineData("An\0na")]
    [InlineData("An\nna")]
    [InlineData("An\tna")]
    [InlineData("Anna\r\n")]
    public async Task Update_WithAControlCharacterInTheName_IsRejectedBeforeTheAccountIsAsked(string name)
    {
        var result = await _bed.UpdateAsync(name, "Bio");

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "profile.text.invalid");
        Assert.Equal("DisplayName", result.Error.InvalidField);
        Assert.Empty(_bed.Account.RenameCalls);
        Assert.Empty(_bed.Repository.Profiles);
    }

    [Fact]
    public async Task Update_WhenTheAccountRejectsTheName_PassesTheErrorOn_AndKeepsTheOldBio()
    {
        await _bed.UpdateAsync("Ann", "Old bio");
        var rejection = Error.Validation("value.is.required", "DisplayName is required", "DisplayName");
        _bed.Account.RenameError = rejection;

        var result = await _bed.UpdateAsync("", "New bio");

        Assert.Equal(rejection, result.Error);
        Assert.Equal("Old bio", _bed.Repository.Profiles[_bed.Ann].Bio);
    }

    [Fact]
    public async Task Update_WhenTheNameWasChangedAtTheSameTime_PassesTheConflictOnUnchanged_AndKeepsTheOldBio()
    {
        await _bed.UpdateAsync("Ann", "Old bio");
        var conflict = Error.Conflict("auth.user.changed.concurrently", "The account was changed at the same time; try again");
        _bed.Account.RenameError = conflict;

        var result = await _bed.UpdateAsync("Anna", "New bio");

        // The same code, message and type, so the client gets exactly what the owner of the account reported.
        Assert.Equal(conflict, result.Error);
        Assert.Equal(ErrorType.CONFLICT, result.Error.Type);
        Assert.Equal("Old bio", _bed.Repository.Profiles[_bed.Ann].Bio);
    }

    [Fact]
    public async Task Update_WhenTheAccountNoLongerExists_IsNotFound_AndStoresNothing()
    {
        _bed.Account.Names.Remove(_bed.Ann);

        var result = await _bed.UpdateAsync("Ann", "Bio");

        ErrorAssert.Fails(result, ErrorType.NOT_FOUND);
        Assert.Empty(_bed.Repository.Profiles);
    }

    [Fact]
    public async Task Update_WhenSavingTheBioFails_KeepsTheNewName_AndRepeatingCompletesIt()
    {
        _bed.Repository.FailProfileWrites = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _bed.UpdateAsync("Anna", "Bio"));
        Assert.Equal("Anna", _bed.Account.Names[_bed.Ann]);
        Assert.Empty(_bed.Repository.Profiles);

        _bed.Repository.FailProfileWrites = false;
        var repeated = await _bed.UpdateAsync("Anna", "Bio");

        Assert.Equal(new ProfileDto(_bed.Ann, "Anna", "Bio", HasAvatar: false), repeated.Value);
    }

    [Fact]
    public async Task Update_WhenAnotherRequestCreatesTheProfileFirst_ChangesThatProfile()
    {
        var other = UserProfile.Create(_bed.Ann, "From the other request", _bed.Clock.GetUtcNow()).Value;
        _bed.Repository.BeforeAddProfile = () => _bed.Repository.Profiles.TryAdd(_bed.Ann, other);

        var result = await _bed.UpdateAsync("Ann", "Mine");

        Assert.Equal("Mine", result.Value.Bio);
        Assert.Same(other, Assert.Single(_bed.Repository.Profiles).Value);
        Assert.Equal("Mine", other.Bio);
    }

    [Fact]
    public async Task Users_SeeAndChangeOnlyTheirOwnProfile()
    {
        await _bed.UpdateAsync("Ann", "Ann's bio");
        _bed.User.SignInAs(_bed.Bob);

        var before = await _bed.GetAsync();
        await _bed.UpdateAsync("Robert", "Bob's bio");

        Assert.Equal(new ProfileDto(_bed.Bob, "Bob", Bio: null, HasAvatar: false), before.Value);
        Assert.Equal("Ann's bio", _bed.Repository.Profiles[_bed.Ann].Bio);
        Assert.Equal("Ann", _bed.Account.Names[_bed.Ann]);
        Assert.Equal("Bob's bio", _bed.Repository.Profiles[_bed.Bob].Bio);
    }
}
