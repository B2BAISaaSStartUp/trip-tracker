using System.Reflection;
using System.Text;
using System.Text.Json;
using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;
using TripTracker.Api.Controllers;
using TripTracker.Profile.Contracts;
using TripTracker.SharedKernel.TripTracker.Framework.EndpointResults;
using TripTracker.SharedKernel.TripTracker.Profile;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace TripTracker.Api.Tests.Controllers;

public class ProfileControllerTests : IDisposable
{
    private readonly FakeProfileService _profiles = new();
    private readonly ServiceProvider _services = new ServiceCollection().AddLogging().BuildServiceProvider();
    private readonly DefaultHttpContext _http;
    private readonly ProfileController _controller;

    public ProfileControllerTests()
    {
        _http = new DefaultHttpContext { RequestServices = _services };
        _http.Response.Body = new MemoryStream();
        _controller = new ProfileController(_profiles)
        {
            ControllerContext = new ControllerContext { HttpContext = _http },
        };
    }

    public void Dispose() => _services.Dispose();

    private static IEnumerable<MethodInfo> Actions() =>
        typeof(ProfileController).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);

    private static MethodInfo UploadAction() => typeof(ProfileController).GetMethod(nameof(ProfileController.UploadAvatar))!;

    // What the client declares is deliberately a lie wherever a test passes it.
    private static UploadAvatarForm Form(byte[] content, string declaredType, string fileName) =>
        new()
        {
            File = new FormFile(new MemoryStream(content), 0, content.Length, "file", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = declaredType,
            },
        };

    private async Task<(int Status, string Body)> ExecuteAsync(IResult result)
    {
        await result.ExecuteAsync(_http);
        return (_http.Response.StatusCode, Encoding.UTF8.GetString(((MemoryStream)_http.Response.Body).ToArray()));
    }

    private static string ErrorCode(string body)
    {
        using var json = JsonDocument.Parse(body);
        return json.RootElement.GetProperty("errors")[0].GetProperty("code").GetString()!;
    }

    [Fact]
    public void Endpoints_AreExactlyTheProfileOnes_AndNoneTakesAUserId()
    {
        var endpoints = Actions()
            .Select(a => (Action: a, Http: a.GetCustomAttribute<HttpMethodAttribute>()!))
            .Select(a => $"{a.Http.HttpMethods.Single()} {a.Http.Template}".TrimEnd())
            .Order(StringComparer.Ordinal);

        Assert.Equal(
            ["DELETE avatar", "GET", "GET avatar", "GET statistics", "PUT", "PUT avatar"],
            endpoints);
        Assert.DoesNotContain(
            Actions().SelectMany(a => a.GetParameters()),
            p => p.ParameterType == typeof(Guid) || p.ParameterType == typeof(Guid?));
    }

    [Fact]
    public void EveryEndpoint_RequiresSignIn()
    {
        Assert.All(Actions(), action =>
        {
            Assert.NotNull(action.GetCustomAttribute<AuthorizeAttribute>());
            Assert.Null(action.GetCustomAttribute<AllowAnonymousAttribute>());
        });
    }

    [Fact]
    public void UploadAvatar_AcceptsOnlyAMultipartBodyOfLimitedSize()
    {
        var limit = UploadAction().GetCustomAttributesData()
            .Single(a => a.AttributeType == typeof(RequestSizeLimitAttribute));
        var consumes = UploadAction().GetCustomAttribute<ConsumesAttribute>()!;

        Assert.Equal(AvatarLimits.MaxRequestBytes, limit.ConstructorArguments.Single().Value);
        Assert.Equal(["multipart/form-data"], consumes.ContentTypes);
    }

    [Fact]
    public async Task UploadAvatar_PassesOnTheBytesAndTheirLength_AndNothingTheClientDeclared()
    {
        var gif = Encoding.ASCII.GetBytes("GIF89a pretending to be a PNG");

        await _controller.UploadAvatar(Form(gif, "image/png", "photo.png"), CancellationToken.None);

        // The request type has no room for a content type or a file name, so the module has to look at the bytes.
        Assert.Equal(
            [nameof(AvatarUploadRequest.Content), nameof(AvatarUploadRequest.Length)],
            typeof(AvatarUploadRequest).GetProperties().Select(p => p.Name));
        Assert.Equal(gif, _profiles.UploadedBytes);
        Assert.Equal(gif.Length, _profiles.UploadedLength);
    }

    [Fact]
    public async Task UploadAvatar_WithoutAFile_PassesOnAnEmptyOne()
    {
        await _controller.UploadAvatar(new UploadAvatarForm(), CancellationToken.None);

        Assert.Equal(0, _profiles.UploadedLength);
        Assert.Empty(_profiles.UploadedBytes!);
    }

    [Fact]
    public void ErrorMapper_MapsAConflictTo409()
    {
        Assert.Equal(StatusCodes.Status409Conflict, ErrorHttpStatusMapper.Map(ErrorType.CONFLICT));
    }

    [Fact]
    public async Task UploadAvatar_WhenTheAvatarKeepsChanging_Answers409()
    {
        // The module's own tests prove that this is the code and type its service returns.
        _profiles.Upload = Error.Conflict("profile.avatar.changed.concurrently", "The avatar was changed at the same time");

        var result = await _controller.UploadAvatar(Form([1, 2, 3], "image/png", "a.png"), CancellationToken.None);
        var (status, body) = await ExecuteAsync(result);

        Assert.Equal(StatusCodes.Status409Conflict, status);
        Assert.Equal("profile.avatar.changed.concurrently", ErrorCode(body));
    }

    [Theory]
    [InlineData(ErrorType.VALIDATION, StatusCodes.Status400BadRequest)]
    [InlineData(ErrorType.UNAUTHORIZED, StatusCodes.Status401Unauthorized)]
    [InlineData(ErrorType.NOT_FOUND, StatusCodes.Status404NotFound)]
    public async Task Update_TurnsAFailureIntoItsStatus(ErrorType type, int expected)
    {
        _profiles.Profile = type switch
        {
            ErrorType.VALIDATION => Error.Validation("some.code", "Message"),
            ErrorType.UNAUTHORIZED => Error.Unauthorized("some.code", "Message"),
            _ => Error.NotFound("some.code", "Message"),
        };

        var result = await _controller.Update(new UpdateProfileRequest("Ann", null), CancellationToken.None);
        var (status, body) = await ExecuteAsync(result);

        Assert.Equal(expected, status);
        Assert.Equal("some.code", ErrorCode(body));
    }

    [Fact]
    public async Task Get_ReturnsTheProfileInAnEnvelope()
    {
        _profiles.Profile = new ProfileDto(Guid.NewGuid(), "Ann", "Bio", HasAvatar: true);

        var (status, body) = await ExecuteAsync(await _controller.Get(CancellationToken.None));

        Assert.Equal(StatusCodes.Status200OK, status);
        using var json = JsonDocument.Parse(body);
        Assert.Equal("Ann", json.RootElement.GetProperty("result").GetProperty("displayName").GetString());
    }

    [Fact]
    public async Task GetStatistics_SendsUnknownValuesAsNull_NotZero()
    {
        _profiles.Statistics = new ProfileStatisticsDto(3, CountriesVisited: null, DistanceKm: null);

        var (status, body) = await ExecuteAsync(await _controller.GetStatistics(CancellationToken.None));

        Assert.Equal(StatusCodes.Status200OK, status);
        Assert.Contains("\"tripCount\":3,\"countriesVisited\":null,\"distanceKm\":null", body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("image/jpeg")]
    [InlineData("image/png")]
    public async Task GetAvatar_ServesTheStoredType_ThatTheBrowserMustNotGuessOrCache(string contentType)
    {
        byte[] content = [9, 8, 7, 6];
        _profiles.Avatar = new AvatarContent(content, contentType);

        var result = await _controller.GetAvatar(CancellationToken.None);
        await result.ExecuteAsync(_http);

        Assert.Equal(StatusCodes.Status200OK, _http.Response.StatusCode);
        Assert.Equal(contentType, _http.Response.ContentType);
        Assert.Equal("nosniff", _http.Response.Headers["X-Content-Type-Options"]);
        Assert.Equal("private, no-store", _http.Response.Headers.CacheControl);
        Assert.Equal(content, ((MemoryStream)_http.Response.Body).ToArray());
    }

    [Fact]
    public async Task GetAvatar_WhenThereIsNone_Answers404()
    {
        _profiles.Avatar = Error.NotFound("profile.avatar.not.found", "You have no avatar");

        var (status, body) = await ExecuteAsync(await _controller.GetAvatar(CancellationToken.None));

        Assert.Equal(StatusCodes.Status404NotFound, status);
        Assert.Equal("profile.avatar.not.found", ErrorCode(body));
    }

    [Fact]
    public async Task RemoveAvatar_Answers204()
    {
        var (status, body) = await ExecuteAsync(await _controller.RemoveAvatar(CancellationToken.None));

        Assert.Equal(StatusCodes.Status204NoContent, status);
        Assert.Empty(body);
    }

    private sealed class FakeProfileService : IProfileService
    {
        public Result<ProfileDto, Error> Profile { get; set; } = new ProfileDto(Guid.Empty, "Name", null, false);

        public Result<ProfileDto, Error> Upload { get; set; } = new ProfileDto(Guid.Empty, "Name", null, true);

        public Result<AvatarContent, Error> Avatar { get; set; }

        public Result<ProfileStatisticsDto, Error> Statistics { get; set; }

        public byte[]? UploadedBytes { get; private set; }

        public long UploadedLength { get; private set; }

        public Task<Result<ProfileDto, Error>> GetAsync(CancellationToken ct) => Task.FromResult(Profile);

        public Task<Result<ProfileDto, Error>> UpdateAsync(UpdateProfileRequest request, CancellationToken ct) =>
            Task.FromResult(Profile);

        public async Task<Result<ProfileDto, Error>> SetAvatarAsync(AvatarUploadRequest request, CancellationToken ct)
        {
            using var copy = new MemoryStream();
            await request.Content.CopyToAsync(copy, ct);
            UploadedBytes = copy.ToArray();
            UploadedLength = request.Length;
            return Upload;
        }

        public Task<Result<AvatarContent, Error>> GetAvatarAsync(CancellationToken ct) => Task.FromResult(Avatar);

        public Task<UnitResult<Error>> RemoveAvatarAsync(CancellationToken ct) =>
            Task.FromResult(UnitResult.Success<Error>());

        public Task<Result<ProfileStatisticsDto, Error>> GetStatisticsAsync(CancellationToken ct) =>
            Task.FromResult(Statistics);
    }
}
