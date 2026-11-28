using TripTracker.Profile.Domain;
using TripTracker.Profile.Tests.Fakes;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Tests.Domain;

public class UserProfileTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static UserProfile Valid(string? bio = "Traveller") =>
        UserProfile.Create(Guid.NewGuid(), bio, Now).Value;

    [Fact]
    public void Create_KeepsTheUserTheTrimmedBioAndTheTime()
    {
        var userId = Guid.NewGuid();

        var profile = UserProfile.Create(userId, "  Likes mountains  ", Now).Value;

        Assert.Equal(userId, profile.UserId);
        Assert.Equal("Likes mountains", profile.Bio);
        Assert.Equal(Now, profile.UpdatedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \r\n\t ")]
    public void Create_WithABlankBio_HasNone(string? bio)
    {
        Assert.Null(Valid(bio).Bio);
    }

    [Fact]
    public void Create_WithoutAUser_Fails()
    {
        var result = UserProfile.Create(Guid.Empty, "Bio", Now);

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "value.is.required");
    }

    [Fact]
    public void Create_LimitsTheBioAfterTrimming()
    {
        var longest = new string('b', UserProfile.BioMaxLength);

        Assert.Equal(longest, Valid($"  {longest}  ").Bio);
        ErrorAssert.Fails(
            UserProfile.Create(Guid.NewGuid(), longest + "b", Now),
            ErrorType.VALIDATION,
            "value.too.long");
    }

    [Theory]
    [InlineData("\0")]
    [InlineData("before\0after")]
    [InlineData("before\u0007after")]
    [InlineData("before\u001Bafter")]
    [InlineData("before\u007Fafter")]
    [InlineData("before\u009Fafter")]
    public void Create_WithAControlCharacter_Fails(string bio)
    {
        var result = UserProfile.Create(Guid.NewGuid(), bio, Now);

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "profile.text.invalid");
        Assert.Equal("Bio", result.Error.InvalidField);
    }

    [Fact]
    public void Create_KeepsTabsAndLineBreaksInsideTheBio()
    {
        const string bio = "First line\r\nSecond\tline\nThird";

        Assert.Equal(bio, Valid(bio).Bio);
    }

    [Fact]
    public void ChangeBio_ReplacesTheBioAndTheTime()
    {
        var profile = Valid();
        var later = Now.AddHours(1);

        var result = profile.ChangeBio(" New bio ", later);

        Assert.True(result.IsSuccess);
        Assert.Equal("New bio", profile.Bio);
        Assert.Equal(later, profile.UpdatedAt);
    }

    [Fact]
    public void ChangeBio_WhenRejected_ChangesNothing()
    {
        var profile = Valid();

        var result = profile.ChangeBio("bad\0bio", Now.AddHours(1));

        ErrorAssert.Fails(result, ErrorType.VALIDATION);
        Assert.Equal("Traveller", profile.Bio);
        Assert.Equal(Now, profile.UpdatedAt);
    }

    [Theory]
    [InlineData("Ann", true)]
    [InlineData(null, true)]
    [InlineData("Дмитро \U0001F30D", true)]
    [InlineData("Ann\nBob", false)]
    [InlineData("Ann\tBob", false)]
    [InlineData("Ann\0", false)]
    public void IsAllowedInName_RefusesEveryControlCharacter(string? name, bool allowed)
    {
        Assert.Equal(allowed, ProfileText.IsAllowedInName(name));
    }
}
