using System.Net;
using System.Net.Http.Headers;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.Web.Models;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Services;

/// <summary>The calls behind the photos of a trip that a guest opens with a share link.</summary>
public class ApiClientSharedPhotoTests
{
    private static readonly Guid TripId = Guid.Parse("3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01");
    private static readonly Guid PhotoId = Guid.Parse("9a7d1c52-4e0b-4f6a-8b3e-2d5c7f1a9e04");

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];

    [Theory]
    [InlineData("photos", "/3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01/photos?shareToken=To_ken-1")]
    [InlineData("thumbnail", "/3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01/photos/9a7d1c52-4e0b-4f6a-8b3e-2d5c7f1a9e04/thumbnail?shareToken=To_ken-1")]
    public async Task Call_SignedOut_SendsGetWithTheShareTokenInTheQueryAndNoAuthorization(string call, string suffix)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, Image(Jpeg));
        var session = new FakeAuthSession();

        await CallAsync(Client(new BearerTokenHandler(session) { InnerHandler = http }), call, "To_ken-1");

        Assert.Equal(HttpMethod.Get, http.Method);
        Assert.Equal($"http://api.test/api/trips{suffix}", http.RequestUri!.AbsoluteUri);
        Assert.Null(http.Authorization);
        Assert.Null(http.RequestBody);
    }

    [Theory]
    [InlineData("photos")]
    [InlineData("thumbnail")]
    public async Task Call_SignedIn_StillGoesOutAsAGuestAndNeverPutsTheUserTokenInTheAddress(string call)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, Image(Jpeg));
        var session = new FakeAuthSession { AccessToken = "access-token" };

        await CallAsync(Client(new BearerTokenHandler(session) { InnerHandler = http }), call, "token");

        Assert.Null(http.Authorization);
        Assert.DoesNotContain("access-token", http.RequestUri!.AbsoluteUri, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("photos")]
    [InlineData("thumbnail")]
    public async Task Call_Unauthorized_KeepsTheSession(string call)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.Unauthorized);
        var session = new FakeAuthSession { AccessToken = "access-token" };

        await CallAsync(Client(new BearerTokenHandler(session) { InnerHandler = http }), call, "token");

        Assert.Equal(0, session.SignOuts);
    }

    [Theory]
    [InlineData("photos", "?shareToken=a%20b%2Fc%26d%3De%23f")]
    [InlineData("thumbnail", "?shareToken=a%20b%2Fc%26d%3De%23f")]
    public async Task Call_TokenWithReservedCharacters_IsEscaped(string call, string ending)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, Image(Jpeg));

        await CallAsync(Client(http), call, "a b/c&d=e#f");

        Assert.EndsWith(ending, http.RequestUri!.AbsoluteUri, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("photos")]
    [InlineData("thumbnail")]
    public async Task Call_TripNotFound_KeepsTheApiError(string call)
    {
        var body = ServerResponses.Failed(Error.NotFound("trip.not.found", "Trip was not found"));
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.NotFound, body);

        var errors = await CallAsync(Client(http), call, "token");

        var error = Assert.Single(errors);
        Assert.Equal("trip.not.found", error.Code);
        Assert.Equal(ErrorType.NOT_FOUND, error.Type);
    }

    [Theory]
    [InlineData("photos")]
    [InlineData("thumbnail")]
    public async Task Call_EmptyServerError_ReturnsErrorForTheStatus(string call)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.InternalServerError);

        var errors = await CallAsync(Client(http), call, "token");

        Assert.Equal("client.server.error", Assert.Single(errors).Code);
    }

    [Theory]
    [InlineData("photos")]
    [InlineData("thumbnail")]
    public async Task Call_ServerUnreachable_ReturnsNetworkError(string call)
    {
        var http = StubHttpMessageHandler.Throwing(new HttpRequestException("connection refused"));

        var errors = await CallAsync(Client(http), call, "token");

        Assert.Equal("client.network.unreachable", Assert.Single(errors).Code);
    }

    [Fact]
    public async Task GetSharedPhotos_Success_ReadsThePhotosWithoutAnyPosition()
    {
        var photo = TestPhotos.Photo("IMG_1.jpg", markerId: Guid.NewGuid());
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, ServerResponses.Ok(new[] { photo }));

        var result = await Client(http).GetSharedPhotosAsync(TripId, "token");

        Assert.Equal([photo], result.Value);
        Assert.Null(result.Value[0].Latitude);
    }

    [Fact]
    public async Task GetSharedThumbnail_Jpeg_ReturnsADataAddressOfTheBytes()
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, Image(Jpeg));

        var result = await Client(http).GetSharedThumbnailAsync(TripId, PhotoId, "token");

        Assert.Equal($"data:image/jpeg;base64,{Convert.ToBase64String(Jpeg)}", result.Value.DataUrl);
    }

    [Fact]
    public async Task GetSharedThumbnail_TypeIsNotJpegOrPng_Fails()
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, Image(Jpeg, "image/svg+xml"));

        var result = await Client(http).GetSharedThumbnailAsync(TripId, PhotoId, "token");

        Assert.Equal("client.photo.unsupported", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public async Task GetSharedThumbnail_TooMuchData_StopsReadingAtTheLimit()
    {
        var content = new StreamedContent(50_000_000, "image/jpeg", announceLength: false);
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, content);

        var result = await Client(http).GetSharedThumbnailAsync(TripId, PhotoId, "token");

        Assert.Equal("client.photo.too.large", Assert.Single(result.Errors).Code);
        Assert.InRange(content.BytesRead, PhotoThumbnail.MaxBytes + 1, PhotoThumbnail.MaxBytes + (16 * 1024));
    }

    private static ByteArrayContent Image(byte[] bytes, string mediaType = "image/jpeg") => new(bytes)
    {
        Headers = { ContentType = new MediaTypeHeaderValue(mediaType) },
    };

    private static async Task<IReadOnlyList<ApiError>> CallAsync(IApiClient client, string call, string token) =>
        call switch
        {
            "photos" => (await client.GetSharedPhotosAsync(TripId, token)).Errors,
            "thumbnail" => (await client.GetSharedThumbnailAsync(TripId, PhotoId, token)).Errors,
            _ => throw new ArgumentOutOfRangeException(nameof(call), call, null),
        };

    private static ApiClient Client(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://api.test/") });
}
