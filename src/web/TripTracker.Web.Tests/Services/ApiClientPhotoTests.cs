using System.Net;
using System.Net.Http.Headers;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.Web.Models;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Services;

/// <summary>The calls behind the photo gallery of a trip.</summary>
public class ApiClientPhotoTests
{
    private static readonly Guid TripId = Guid.Parse("3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01");
    private static readonly Guid PhotoId = Guid.Parse("9a7d1c52-4e0b-4f6a-8b3e-2d5c7f1a9e04");

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46];

    [Theory]
    [InlineData("photos", "api/trips/3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01/photos")]
    [InlineData("thumbnail", "api/trips/3f2b8f0e-1c1a-4f4e-9d2a-7c1e5b6a0a01/photos/9a7d1c52-4e0b-4f6a-8b3e-2d5c7f1a9e04/thumbnail")]
    public async Task Call_SignedIn_SendsGetToItsRouteWithTheTokenOnlyInTheHeader(string call, string route)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, new ByteArrayContent(Jpeg)
        {
            Headers = { ContentType = new MediaTypeHeaderValue("image/jpeg") },
        });
        var session = new FakeAuthSession { AccessToken = "access-token" };

        await CallAsync(Client(new BearerTokenHandler(session) { InnerHandler = http }), call);

        Assert.Equal(HttpMethod.Get, http.Method);
        Assert.Equal($"http://api.test/{route}", http.RequestUri!.AbsoluteUri);
        Assert.Equal("Bearer access-token", http.Authorization);
        Assert.DoesNotContain("access-token", http.RequestUri.AbsoluteUri, StringComparison.Ordinal);
        Assert.Null(http.RequestBody);
    }

    [Fact]
    public async Task GetPhotos_Success_ReadsTheFieldsAndTheCoordinatesTheServerSent()
    {
        var located = TestPhotos.Photo("IMG_1.jpg", markerId: Guid.NewGuid(), latitude: 49.84, longitude: 24.03);
        var plain = TestPhotos.Photo("IMG_2.jpg");
        var heic = TestPhotos.Photo("IMG_3.heic", hasThumbnail: false, contentType: "image/heic");
        var http = StubHttpMessageHandler.Responding(
            HttpStatusCode.OK,
            ServerResponses.Ok(new[] { located, plain, heic }));

        var result = await Client(http).GetPhotosAsync(TripId);

        Assert.True(result.IsSuccess);
        Assert.Equal([located, plain, heic], result.Value);
        Assert.Equal(49.84, result.Value[0].Latitude);
        Assert.Null(result.Value[1].Latitude);
        Assert.False(result.Value[2].HasThumbnail);
    }

    [Fact]
    public async Task GetPhotos_NoPhotos_ReturnsAnEmptyList()
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, ServerResponses.Ok(Array.Empty<object>()));

        var result = await Client(http).GetPhotosAsync(TripId);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Theory]
    [InlineData("photos")]
    [InlineData("thumbnail")]
    public async Task Call_TripNotFound_KeepsTheErrorOfTheEnvelope(string call)
    {
        var body = ServerResponses.Failed(Error.NotFound("trip.not.found", "Trip was not found"));
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.NotFound, body);

        var errors = await CallAsync(Client(http), call);

        var error = Assert.Single(errors);
        Assert.Equal("trip.not.found", error.Code);
        Assert.Equal(ErrorType.NOT_FOUND, error.Type);
    }

    [Fact]
    public async Task GetThumbnail_PhotoHasNone_KeepsTheErrorOfTheEnvelope()
    {
        var body = ServerResponses.Failed(Error.NotFound("photo.thumbnail.unavailable", "This photo has no thumbnail"));
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.NotFound, body);

        var result = await Client(http).GetThumbnailAsync(TripId, PhotoId);

        Assert.False(result.IsSuccess);
        Assert.Equal("photo.thumbnail.unavailable", Assert.Single(result.Errors).Code);
    }

    [Theory]
    [InlineData("photos", HttpStatusCode.NotFound, "client.resource.not.found", ErrorType.NOT_FOUND)]
    [InlineData("photos", HttpStatusCode.Unauthorized, "client.auth.required", ErrorType.UNAUTHORIZED)]
    [InlineData("photos", HttpStatusCode.Forbidden, "client.access.forbidden", ErrorType.FORBIDDEN)]
    [InlineData("photos", HttpStatusCode.InternalServerError, "client.server.error", ErrorType.INTERNAL)]
    [InlineData("thumbnail", HttpStatusCode.NotFound, "client.resource.not.found", ErrorType.NOT_FOUND)]
    [InlineData("thumbnail", HttpStatusCode.Unauthorized, "client.auth.required", ErrorType.UNAUTHORIZED)]
    [InlineData("thumbnail", HttpStatusCode.Forbidden, "client.access.forbidden", ErrorType.FORBIDDEN)]
    [InlineData("thumbnail", HttpStatusCode.InternalServerError, "client.server.error", ErrorType.INTERNAL)]
    public async Task Call_AnswerWithoutBody_ReturnsTheErrorOfTheStatus(
        string call,
        HttpStatusCode status,
        string code,
        ErrorType type)
    {
        // The API answers a missing or expired token with 401 and an empty body.
        var http = StubHttpMessageHandler.Responding(status);

        var errors = await CallAsync(Client(http), call);

        var error = Assert.Single(errors);
        Assert.Equal(code, error.Code);
        Assert.Equal(type, error.Type);
    }

    [Theory]
    [InlineData("photos")]
    [InlineData("thumbnail")]
    public async Task Call_ServerInternalError_ReplacesTheServerMessage(string call)
    {
        var body = ServerResponses.Failed(Error.Internal("server.internal", "System.InvalidOperationException: secret"));
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.InternalServerError, body);

        var errors = await CallAsync(Client(http), call);

        var error = Assert.Single(errors);
        Assert.Equal("server.internal", error.Code);
        Assert.DoesNotContain("secret", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("photos")]
    [InlineData("thumbnail")]
    public async Task Call_ServerUnreachable_ReturnsNetworkError(string call)
    {
        var http = StubHttpMessageHandler.Throwing(new HttpRequestException("connection refused"));

        var errors = await CallAsync(Client(http), call);

        Assert.Equal("client.network.unreachable", Assert.Single(errors).Code);
    }

    [Theory]
    [InlineData("photos")]
    [InlineData("thumbnail")]
    public async Task Call_ServerTakesTooLong_ReturnsTimeoutError(string call)
    {
        // HttpClient reports its own timeout as a cancellation the caller did not ask for.
        var http = StubHttpMessageHandler.Throwing(new TaskCanceledException("timeout"));

        var errors = await CallAsync(Client(http), call);

        Assert.Equal("client.network.timeout", Assert.Single(errors).Code);
    }

    [Theory]
    [InlineData("photos")]
    [InlineData("thumbnail")]
    public async Task Call_CancelledByTheCaller_Throws(string call)
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CallAsync(Client(http), call, cancellation.Token));
    }

    [Fact]
    public async Task GetThumbnail_StreamBreaksWhileReading_ReturnsNetworkError()
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, new BrokenContent());

        var result = await Client(http).GetThumbnailAsync(TripId, PhotoId);

        Assert.Equal("client.network.unreachable", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public async Task GetThumbnail_Jpeg_ReturnsADataAddressOfTheBytes()
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, Image("image/jpeg", Jpeg));

        var result = await Client(http).GetThumbnailAsync(TripId, PhotoId);

        Assert.True(result.IsSuccess);
        Assert.Equal($"data:image/jpeg;base64,{Convert.ToBase64String(Jpeg)}", result.Value.DataUrl);
    }

    [Fact]
    public async Task GetThumbnail_Png_ReturnsADataAddressOfTheBytes()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, Image("image/png", png));

        var result = await Client(http).GetThumbnailAsync(TripId, PhotoId);

        Assert.Equal($"data:image/png;base64,{Convert.ToBase64String(png)}", result.Value.DataUrl);
    }

    [Theory]
    [InlineData("IMAGE/JPEG")]
    [InlineData("Image/Jpeg")]
    public async Task GetThumbnail_TypeInOtherCase_IsWrittenInTheAddressInLowerCase(string mediaType)
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, Image(mediaType, Jpeg));

        var result = await Client(http).GetThumbnailAsync(TripId, PhotoId);

        Assert.StartsWith("data:image/jpeg;base64,", result.Value.DataUrl, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("image/svg+xml")]
    [InlineData("image/gif")]
    [InlineData("image/heic")]
    [InlineData("text/html")]
    [InlineData("application/json")]
    [InlineData("application/octet-stream")]
    public async Task GetThumbnail_TypeIsNotJpegOrPng_FailsAndNeverBuildsAnAddress(string mediaType)
    {
        var content = new StreamedContent(1024, mediaType, announceLength: true);
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, content);

        var result = await Client(http).GetThumbnailAsync(TripId, PhotoId);

        Assert.False(result.IsSuccess);
        Assert.Equal("client.photo.unsupported", Assert.Single(result.Errors).Code);
        Assert.Equal(0, content.BytesRead);
    }

    [Fact]
    public async Task GetThumbnail_NoTypeAtAll_Fails()
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, new ByteArrayContent(Jpeg));

        var result = await Client(http).GetThumbnailAsync(TripId, PhotoId);

        Assert.Equal("client.photo.unsupported", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public async Task GetThumbnail_AsLargeAsTheLimit_Succeeds()
    {
        var bytes = new byte[PhotoThumbnail.MaxBytes];
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, Image("image/jpeg", bytes));

        var result = await Client(http).GetThumbnailAsync(TripId, PhotoId);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task GetThumbnail_LengthAnnouncedOverTheLimit_FailsWithoutReadingTheBody()
    {
        var content = new StreamedContent(PhotoThumbnail.MaxBytes + 1, "image/jpeg", announceLength: true);
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, content);

        var result = await Client(http).GetThumbnailAsync(TripId, PhotoId);

        Assert.Equal("client.photo.too.large", Assert.Single(result.Errors).Code);
        Assert.Equal(0, content.BytesRead);
    }

    [Fact]
    public async Task GetThumbnail_NoLengthAnnouncedAndTooMuchData_StopsReadingAtTheLimit()
    {
        var content = new StreamedContent(50_000_000, "image/jpeg", announceLength: false);
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, content);

        var result = await Client(http).GetThumbnailAsync(TripId, PhotoId);

        Assert.Equal("client.photo.too.large", Assert.Single(result.Errors).Code);

        // Not the whole body: a little more than the limit, as far as the last chunk goes.
        Assert.InRange(content.BytesRead, PhotoThumbnail.MaxBytes + 1, PhotoThumbnail.MaxBytes + (16 * 1024));
    }

    [Fact]
    public async Task GetThumbnail_NoLengthAnnouncedAndAWrongOne_TrustsTheBytesNotTheHeader()
    {
        var content = new StreamedContent(PhotoThumbnail.MaxBytes * 2L, "image/jpeg", announceLength: false);
        content.Headers.ContentLength = 100;
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, content);

        var result = await Client(http).GetThumbnailAsync(TripId, PhotoId);

        Assert.Equal("client.photo.too.large", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public async Task GetThumbnail_EmptyBody_Fails()
    {
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, Image("image/jpeg", []));

        var result = await Client(http).GetThumbnailAsync(TripId, PhotoId);

        Assert.Equal("client.response.invalid", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public async Task GetThumbnail_FailureTexts_AreFixedAndDoNotEchoTheServer()
    {
        var content = new StreamedContent(1024, "text/html", announceLength: true);
        var http = StubHttpMessageHandler.Responding(HttpStatusCode.OK, content);

        var result = await Client(http).GetThumbnailAsync(TripId, PhotoId);

        Assert.Equal("The server sent an image that cannot be shown.", Assert.Single(result.Errors).Message);
    }

    private static ByteArrayContent Image(string mediaType, byte[] bytes) => new(bytes)
    {
        Headers = { ContentType = new MediaTypeHeaderValue(mediaType) },
    };

    private static async Task<IReadOnlyList<ApiError>> CallAsync(
        IApiClient client,
        string call,
        CancellationToken ct = default) => call switch
    {
        "photos" => (await client.GetPhotosAsync(TripId, ct)).Errors,
        "thumbnail" => (await client.GetThumbnailAsync(TripId, PhotoId, ct)).Errors,
        _ => throw new ArgumentOutOfRangeException(nameof(call), call, null),
    };

    private static ApiClient Client(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://api.test/") });

    /// <summary>A body whose stream fails while it is read, as a lost connection does.</summary>
    private sealed class BrokenContent : HttpContent
    {
        public BrokenContent()
        {
            Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        }

        protected override Task<Stream> CreateContentReadStreamAsync() =>
            throw new HttpRequestException("connection lost");

        protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken) =>
            throw new HttpRequestException("connection lost");

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            throw new HttpRequestException("connection lost");

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
