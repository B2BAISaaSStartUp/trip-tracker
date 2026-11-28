using TripTracker.Profile.Contracts;
using TripTracker.Profile.Domain;
using TripTracker.Profile.Tests.Fakes;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Tests.Application;

public class ProfileAvatarTests
{
    private const int MaxSize = (int)AvatarLimits.MaxFileSizeBytes;

    private readonly ProfileTestBed _bed = new();

    [Theory]
    [InlineData("jpeg", "image/jpeg")]
    [InlineData("png", "image/png")]
    public async Task SetAvatar_WithAnAcceptedFile_ServesItWithTheDetectedType(string format, string contentType)
    {
        var file = format == "jpeg" ? TestImages.Jpeg() : TestImages.Png();

        var set = await _bed.SetAvatarAsync(file);
        var avatar = await _bed.GetAvatarAsync();

        Assert.True(set.Value.HasAvatar);
        Assert.Equal(contentType, avatar.Value.ContentType);
        Assert.Equal(file, avatar.Value.Content);
    }

    [Fact]
    public async Task SetAvatar_ReturnsTheWholeProfile()
    {
        await _bed.UpdateAsync("Ann", "Bio");

        var result = await _bed.SetAvatarAsync(TestImages.Jpeg());

        Assert.Equal("Ann", result.Value.DisplayName);
        Assert.Equal("Bio", result.Value.Bio);
    }

    [Theory]
    [InlineData("gif")]
    [InlineData("webp")]
    [InlineData("svg")]
    [InlineData("html")]
    [InlineData("heic")]
    public async Task SetAvatar_WithAnotherSignature_IsRejected_AndStoresNothing(string kind)
    {
        var result = await _bed.SetAvatarAsync(TestImages.NotAccepted(kind));

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "profile.avatar.format.unsupported");
        Assert.Empty(_bed.Repository.Avatars);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task SetAvatar_DeclaredEmpty_IsRequired_WithoutReadingTheFile(long declaredLength)
    {
        var result = await _bed.Service.SetAvatarAsync(
            new AvatarUploadRequest(new UnreadableStream(), declaredLength),
            CancellationToken.None);

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "profile.avatar.required");
        Assert.Equal("File", result.Error.InvalidField);
    }

    [Fact]
    public async Task SetAvatar_WithNoBytesBehindADeclaredLength_IsRequired()
    {
        var result = await _bed.SetAvatarAsync([], declaredLength: 100);

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "profile.avatar.required");
        Assert.Empty(_bed.Repository.Avatars);
    }

    [Fact]
    public async Task SetAvatar_OfExactlyTwoMegabytes_IsAccepted()
    {
        var file = TestImages.Jpeg(MaxSize);

        var result = await _bed.SetAvatarAsync(file);

        Assert.True(result.IsSuccess);
        Assert.Equal(MaxSize, _bed.Repository.Avatars[_bed.Ann].Content.Length);
    }

    [Fact]
    public async Task SetAvatar_DeclaredTooLarge_IsRejected_WithoutReadingTheFile()
    {
        var result = await _bed.Service.SetAvatarAsync(
            new AvatarUploadRequest(new UnreadableStream(), MaxSize + 1L),
            CancellationToken.None);

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "profile.avatar.too.large");
        Assert.Equal("File", result.Error.InvalidField);
    }

    [Fact]
    public async Task SetAvatar_LargerThanItsDeclaredLength_IsRejected()
    {
        var result = await _bed.SetAvatarAsync(TestImages.Jpeg(MaxSize + 1), declaredLength: 100);

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "profile.avatar.too.large");
        Assert.Empty(_bed.Repository.Avatars);
    }

    [Fact]
    public async Task SetAvatar_WithARejectedFile_KeepsTheOldAvatar()
    {
        var old = TestImages.Jpeg();
        await _bed.SetAvatarAsync(old);

        var result = await _bed.SetAvatarAsync(TestImages.NotAccepted("svg"));

        ErrorAssert.Fails(result, ErrorType.VALIDATION);
        Assert.Equal(old, (await _bed.GetAvatarAsync()).Value.Content);
    }

    [Fact]
    public async Task Avatar_CanBeReplacedAndRemoved()
    {
        var png = TestImages.Png(200);
        await _bed.SetAvatarAsync(TestImages.Jpeg());

        await _bed.SetAvatarAsync(png);
        var replaced = await _bed.GetAvatarAsync();

        Assert.Equal("image/png", replaced.Value.ContentType);
        Assert.Equal(png, replaced.Value.Content);

        var removed = await _bed.RemoveAvatarAsync();

        Assert.True(removed.IsSuccess);
        ErrorAssert.Fails(await _bed.GetAvatarAsync(), ErrorType.NOT_FOUND, "profile.avatar.not.found");
        Assert.False((await _bed.GetAsync()).Value.HasAvatar);
    }

    [Fact]
    public async Task GetAvatar_WhenThereIsNone_IsNotFound()
    {
        var result = await _bed.GetAvatarAsync();

        ErrorAssert.Fails(result, ErrorType.NOT_FOUND, "profile.avatar.not.found");
    }

    [Fact]
    public async Task RemoveAvatar_WhenThereIsNone_Succeeds()
    {
        var result = await _bed.RemoveAvatarAsync();

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Users_ReachOnlyTheirOwnAvatar()
    {
        await _bed.SetAvatarAsync(TestImages.Jpeg());
        _bed.User.SignInAs(_bed.Bob);

        var read = await _bed.GetAvatarAsync();
        await _bed.RemoveAvatarAsync();

        ErrorAssert.Fails(read, ErrorType.NOT_FOUND);
        Assert.True(_bed.Repository.Avatars.ContainsKey(_bed.Ann));
    }

    [Fact]
    public async Task SetAvatar_WhenTheAccountNoLongerExists_IsNotFound_AndStoresNothing()
    {
        _bed.Account.Names.Remove(_bed.Ann);

        var result = await _bed.SetAvatarAsync(TestImages.Jpeg());

        ErrorAssert.Fails(result, ErrorType.NOT_FOUND, "auth.user.not.found");
        Assert.Empty(_bed.Repository.Avatars);
    }

    [Fact]
    public async Task SetAvatar_WhenAnotherRequestAddsOneFirst_ReplacesIt()
    {
        var mine = TestImages.Png();
        var other = Avatar.Create(_bed.Ann, TestImages.Jpeg(), _bed.Clock.GetUtcNow()).Value;
        _bed.Repository.BeforeAddAvatar = () => _bed.Repository.Avatars.TryAdd(_bed.Ann, other);

        var result = await _bed.SetAvatarAsync(mine);

        Assert.True(result.IsSuccess);
        Assert.Equal(mine, (await _bed.GetAvatarAsync()).Value.Content);
    }

    [Fact]
    public async Task SetAvatar_WhenTheOldOneIsRemovedMeanwhile_AddsTheNewOne()
    {
        await _bed.SetAvatarAsync(TestImages.Jpeg());
        var mine = TestImages.Png();
        _bed.Repository.BeforeSaveAvatar = () => _bed.Repository.Avatars.Remove(_bed.Ann);

        var result = await _bed.SetAvatarAsync(mine);

        Assert.True(result.IsSuccess);
        Assert.Equal(mine, (await _bed.GetAvatarAsync()).Value.Content);
    }

    [Fact]
    public async Task SetAvatar_WhenOtherRequestsKeepGettingInTheWay_IsAConflict()
    {
        // Every attempt finds no avatar, and every insert then finds one.
        var other = Avatar.Create(_bed.Ann, TestImages.Jpeg(), _bed.Clock.GetUtcNow()).Value;
        _bed.Repository.BeforeAddAvatar = () => _bed.Repository.Avatars.TryAdd(_bed.Ann, other);
        _bed.Repository.BeforeSaveAvatar = () => _bed.Repository.Avatars.Remove(_bed.Ann);

        var result = await _bed.SetAvatarAsync(TestImages.Png());

        // Attempt 1 loses the insert, attempt 2 loses the replacement.
        ErrorAssert.Fails(result, ErrorType.CONFLICT, "profile.avatar.changed.concurrently");
    }

    private sealed class UnreadableStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("The file must not be read.");

        public override int Read(byte[] buffer, int offset, int count) =>
            throw new InvalidOperationException("The file must not be read.");
    }
}
