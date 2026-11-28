using TripTracker.Profile.Application;
using TripTracker.Profile.Contracts;
using TripTracker.Profile.Domain;
using TripTracker.SharedKernel.TripTracker.Core.Validation;
using TripTracker.SharedKernel.TripTracker.Profile;

namespace TripTracker.Profile.Tests.Application;

public class ValidatorTests
{
    [Fact]
    public void Update_WithAValidRequest_Passes()
    {
        var request = new UpdateProfileRequest("Ann", "First line\nSecond line");

        Assert.True(new UpdateProfileRequestValidator().Validate(request).IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Update_LeavesTheOtherNameRulesToTheAccountOwner(string? name)
    {
        var request = new UpdateProfileRequest(name!, null);

        Assert.True(new UpdateProfileRequestValidator().Validate(request).IsValid);
    }

    [Fact]
    public void Update_ChecksTheBioAsItWillBeSaved()
    {
        var padded = "  " + new string('b', UserProfile.BioMaxLength) + "  ";

        Assert.True(new UpdateProfileRequestValidator().Validate(new UpdateProfileRequest("Ann", padded)).IsValid);
    }

    [Fact]
    public void Update_ReportsEachBrokenFieldWithItsCode()
    {
        var request = new UpdateProfileRequest("A\0", new string('b', UserProfile.BioMaxLength + 1));

        var errors = new UpdateProfileRequestValidator().Validate(request).ToList()
            .Select(e => (e.InvalidField, e.Code))
            .ToList();

        Assert.Equal([("DisplayName", "profile.text.invalid"), ("Bio", "value.too.long")], errors);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(AvatarLimits.MaxFileSizeBytes)]
    public void Upload_WithASizeInRange_Passes(long length)
    {
        var request = new AvatarUploadRequest(Stream.Null, length);

        Assert.True(new AvatarUploadRequestValidator().Validate(request).IsValid);
    }

    [Theory]
    [InlineData(0, "profile.avatar.required")]
    [InlineData(-5, "profile.avatar.required")]
    [InlineData(AvatarLimits.MaxFileSizeBytes + 1, "profile.avatar.too.large")]
    public void Upload_WithASizeOutOfRange_ReportsTheFile(long length, string code)
    {
        var request = new AvatarUploadRequest(Stream.Null, length);

        var error = Assert.Single(new AvatarUploadRequestValidator().Validate(request).ToList());

        Assert.Equal(code, error.Code);
        Assert.Equal("File", error.InvalidField);
    }
}
