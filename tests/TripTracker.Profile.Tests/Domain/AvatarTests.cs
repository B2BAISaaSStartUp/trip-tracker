using TripTracker.Profile.Contracts;
using TripTracker.Profile.Domain;
using TripTracker.Profile.Tests.Fakes;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Tests.Domain;

public class AvatarTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private const int MaxSize = (int)AvatarLimits.MaxFileSizeBytes;

    [Fact]
    public void Limit_IsTwoMegabytes()
    {
        Assert.Equal(2 * 1024 * 1024, AvatarLimits.MaxFileSizeBytes);
        Assert.True(AvatarLimits.MaxRequestBytes > AvatarLimits.MaxFileSizeBytes);
    }

    [Fact]
    public void Create_WithAJpeg_DetectsItsType()
    {
        var content = TestImages.Jpeg();

        var avatar = Avatar.Create(Guid.NewGuid(), content, Now).Value;

        Assert.Equal("image/jpeg", avatar.ContentType);
        Assert.Equal(content, avatar.Content);
        Assert.Equal(Now, avatar.UpdatedAt);
    }

    [Fact]
    public void Create_WithAPng_DetectsItsType()
    {
        var avatar = Avatar.Create(Guid.NewGuid(), TestImages.Png(), Now).Value;

        Assert.Equal("image/png", avatar.ContentType);
    }

    [Theory]
    [InlineData("gif")]
    [InlineData("webp")]
    [InlineData("svg")]
    [InlineData("xml")]
    [InlineData("bmp")]
    [InlineData("heic")]
    [InlineData("html")]
    [InlineData("truncated-jpeg")]
    [InlineData("truncated-png")]
    [InlineData("signature-not-at-start")]
    public void Create_WithAnotherSignature_IsUnsupported(string kind)
    {
        var result = Avatar.Create(Guid.NewGuid(), TestImages.NotAccepted(kind), Now);

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "profile.avatar.format.unsupported");
        Assert.Equal("File", result.Error.InvalidField);
    }

    [Fact]
    public void Create_WithAnEmptyFile_Fails()
    {
        var result = Avatar.Create(Guid.NewGuid(), [], Now);

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "profile.avatar.required");
    }

    [Fact]
    public void Create_AcceptsExactlyTheLimit_AndNothingLarger()
    {
        Assert.True(Avatar.Create(Guid.NewGuid(), TestImages.Png(MaxSize), Now).IsSuccess);

        ErrorAssert.Fails(
            Avatar.Create(Guid.NewGuid(), TestImages.Png(MaxSize + 1), Now),
            ErrorType.VALIDATION,
            "profile.avatar.too.large");
    }

    [Fact]
    public void Create_WithoutAUser_Fails()
    {
        var result = Avatar.Create(Guid.Empty, TestImages.Jpeg(), Now);

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "value.is.required");
    }

    [Fact]
    public void Replace_ChangesTheImageTheTypeAndTheTime()
    {
        var avatar = Avatar.Create(Guid.NewGuid(), TestImages.Jpeg(), Now).Value;
        var png = TestImages.Png(128);

        var result = avatar.Replace(png, Now.AddHours(1));

        Assert.True(result.IsSuccess);
        Assert.Equal(png, avatar.Content);
        Assert.Equal("image/png", avatar.ContentType);
        Assert.Equal(Now.AddHours(1), avatar.UpdatedAt);
    }

    [Fact]
    public void Replace_WithARejectedFile_KeepsTheOldOne()
    {
        var jpeg = TestImages.Jpeg();
        var avatar = Avatar.Create(Guid.NewGuid(), jpeg, Now).Value;

        var result = avatar.Replace(TestImages.NotAccepted("gif"), Now.AddHours(1));

        ErrorAssert.Fails(result, ErrorType.VALIDATION);
        Assert.Equal(jpeg, avatar.Content);
        Assert.Equal("image/jpeg", avatar.ContentType);
        Assert.Equal(Now, avatar.UpdatedAt);
    }
}
