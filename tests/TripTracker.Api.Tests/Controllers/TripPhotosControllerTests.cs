using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TripTracker.Api.Controllers;
using TripTracker.Api.Tests.Support;
using TripTracker.Photos.Contracts;
using TripTracker.SharedKernel.TripTracker.Framework.EndpointResults;
using TripTracker.SharedKernel.TripTracker.Photos;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.Trips.Contracts;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace TripTracker.Api.Tests.Controllers;

public class TripPhotosControllerTests : IDisposable
{
    private const string ShareToken = "abc-DEF_123";
    private const string Upload = "Upload";
    private const string List = "List";
    private const string Original = "GetFile";
    private const string Thumbnail = "GetThumbnail";
    private const string Assign = "AssignMarker";
    private const string Delete = "Delete";
    private const string Open = "Open";
    private const string CacheForTheViewerOnly = "private, max-age=3600";

    private static readonly Guid TripId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid PhotoId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
    private static readonly Guid MarkerId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid UserId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    // Not valid text, so that a response that re-encodes the file would show.
    private static readonly byte[] Image = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x80];

    private readonly CallLog _log = new();
    private readonly FakeTripAccess _access;
    private readonly FakePhotos _photos;
    private readonly FakeCurrentUser _user = new() { Id = UserId };
    private readonly ControllerExchange _exchange = new();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly TripPhotosController _controller;

    public TripPhotosControllerTests()
    {
        _access = new FakeTripAccess(_log);
        _photos = new FakePhotos(_log);
        _controller = _exchange.Attach(new TripPhotosController(_photos, _access, _user));
    }

    private CancellationToken Token => _cancellation.Token;

    public void Dispose()
    {
        _exchange.Dispose();
        _cancellation.Dispose();
    }

    [Theory]
    [InlineData(Upload, TripAccessKind.Write, null)]
    [InlineData(List, TripAccessKind.Read, ShareToken)]
    [InlineData(Original, TripAccessKind.Read, ShareToken)]
    [InlineData(Thumbnail, TripAccessKind.Read, ShareToken)]
    [InlineData(Assign, TripAccessKind.Write, null)]
    [InlineData(Delete, TripAccessKind.Write, null)]
    public async Task Action_AsksForAccessFirst_AndCallsTheServiceOnlyAfterTheAnswer(
        string operation,
        TripAccessKind kind,
        string? shareToken)
    {
        var decision = new TaskCompletionSource();
        _access.Decision = decision.Task;
        var asked = new TripAccessRequest(TripId, UserId, shareToken, kind);

        var running = RunAsync(operation);

        Assert.Equal(new object[] { asked }, _log.Calls);

        decision.SetResult();
        await running;

        Assert.Equal(new object[] { asked, ExpectedCall(operation) }, _log.Calls);
        Assert.All(_log.Tokens, token => Assert.Equal(Token, token));
    }

    // NotFound is the answer for another user's private trip; Forbidden for a visible trip the caller does not own.
    [Theory]
    [InlineData(Upload, ErrorType.NOT_FOUND, 404)]
    [InlineData(Upload, ErrorType.FORBIDDEN, 403)]
    [InlineData(List, ErrorType.NOT_FOUND, 404)]
    [InlineData(Original, ErrorType.NOT_FOUND, 404)]
    [InlineData(Thumbnail, ErrorType.NOT_FOUND, 404)]
    [InlineData(Assign, ErrorType.NOT_FOUND, 404)]
    [InlineData(Assign, ErrorType.FORBIDDEN, 403)]
    [InlineData(Delete, ErrorType.NOT_FOUND, 404)]
    [InlineData(Delete, ErrorType.FORBIDDEN, 403)]
    public async Task Action_WhenAccessIsRefused_AnswersWithTheRefusal_AndNeverCallsTheService(
        string operation,
        ErrorType type,
        int expected)
    {
        var refusal = Refusals.Of(type);
        _access.Refusal = refusal;

        var answer = await _exchange.ExecuteAsync(await RunAsync(operation));

        Assert.Equal(expected, answer.Status);
        Assert.Equal(refusal.Code, answer.ErrorCode);
        Assert.IsType<TripAccessRequest>(Assert.Single(_log.Calls));
        AssertNoFileHeaders(answer);
    }

    [Theory]
    [InlineData(List)]
    [InlineData(Original)]
    [InlineData(Thumbnail)]
    public async Task Read_ByAGuest_AsksWithTheShareTokenAndNoUser(string operation)
    {
        _user.Id = null;

        await RunAsync(operation);

        Assert.Equal(new TripAccessRequest(TripId, null, ShareToken, TripAccessKind.Read), _log.Calls[0]);
    }

    [Fact]
    public async Task Upload_PassesTheFileOn_AndAnswers201WithTheAddressOfTheFile()
    {
        var answer = await _exchange.ExecuteAsync(await RunAsync(Upload));

        Assert.Equal(StatusCodes.Status201Created, answer.Status);
        Assert.Equal($"/api/trips/{TripId}/photos/{PhotoId}/file", answer.Headers.Location);
        Assert.Equal(PhotoId, answer.Result.GetProperty("id").GetGuid());
        var upload = Assert.Single(_photos.Uploads);
        Assert.Equal(("rynok.jpg", (long)Image.Length, MarkerId), (upload.FileName, upload.Length, upload.MarkerId));
        Assert.Equal(Image, upload.Content);
    }

    // The file is looked for before access is asked, so the answer is the same for any trip id, existing or not.
    [Fact]
    public async Task Upload_WithoutAFile_Answers400_WithoutAskingForAccess()
    {
        _access.Refusal = Refusals.Of(ErrorType.NOT_FOUND);

        var answer = await _exchange.ExecuteAsync(
            await _controller.Upload(TripId, new UploadPhotoForm { MarkerId = MarkerId }, Token));

        Assert.Equal(StatusCodes.Status400BadRequest, answer.Status);
        Assert.Equal("value.is.required", answer.ErrorCode);
        Assert.Empty(_log.Calls);
    }

    // The size rule belongs to the Photos module: the controller hands it the declared length and passes its answer on.
    [Fact]
    public async Task Upload_OfATooLargeFile_PassesTheDeclaredLengthOn_AndAnswersTheModulesError()
    {
        _photos.Failure = Error.Validation("photo.file.too.large", "The file must not exceed 15 MB", "File");
        var form = new UploadPhotoForm
        {
            File = new FormFile(new MemoryStream(Image), 0, PhotoLimits.MaxFileSizeBytes + 1, "File", "huge.jpg"),
        };

        var answer = await _exchange.ExecuteAsync(await _controller.Upload(TripId, form, Token));

        Assert.Equal(StatusCodes.Status400BadRequest, answer.Status);
        Assert.Equal("photo.file.too.large", answer.ErrorCode);
        Assert.Equal(PhotoLimits.MaxFileSizeBytes + 1, Assert.Single(_photos.Uploads).Length);
        Assert.False(answer.Headers.ContainsKey("Location"));
    }

    // A test server does not enforce the limit, so this checks that the action declares it.
    [Fact]
    public void Upload_LimitsTheRequestBodyToTheModulesMaximum()
    {
        var limit = typeof(TripPhotosController).GetMethod(nameof(TripPhotosController.Upload))!
            .GetCustomAttributesData()
            .Single(attribute => attribute.AttributeType == typeof(RequestSizeLimitAttribute));

        Assert.Equal(PhotoLimits.MaxRequestBytes, Assert.Single(limit.ConstructorArguments).Value);
    }

    [Fact]
    public async Task Upload_OverHttp_BindsTheFormFields_AndIgnoresTheDeclaredContentType()
    {
        using var host = await StartHostAsync();
        var file = new ByteArrayContent(Image);
        file.Headers.ContentType = new MediaTypeHeaderValue("text/html");
        var form = new MultipartFormDataContent
        {
            { file, "File", "rynok.jpg" },
            { new StringContent(MarkerId.ToString()), "MarkerId" },
        };

        var response = await host.GetTestClient().SendAsync(UploadRequest(form));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(new TripAccessRequest(TripId, UserId, null, TripAccessKind.Write), _log.Calls[0]);
        var upload = Assert.Single(_photos.Uploads);
        Assert.Equal(("rynok.jpg", (long)Image.Length, MarkerId), (upload.FileName, upload.Length, upload.MarkerId));
        Assert.Equal(Image, upload.Content);
    }

    [Fact]
    public async Task Upload_OverHttpWithoutTheFileField_Answers400AndCallsNothing()
    {
        using var host = await StartHostAsync();
        var form = new MultipartFormDataContent { { new StringContent(MarkerId.ToString()), "MarkerId" } };

        var response = await host.GetTestClient().SendAsync(UploadRequest(form));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("value.is.required", (await ReadOnlyErrorAsync(response)).Code);
        Assert.Empty(_log.Calls);
    }

    [Fact]
    public async Task Upload_OverHttpWithABrokenForm_Answers400AndCallsNothing()
    {
        using var host = await StartHostAsync();
        var content = new ByteArrayContent(Encoding.ASCII.GetBytes(
            "--edge\r\nContent-Disposition: form-data; name=\"File\"; filename=\"a.png\"\r\n\r\npartial"));
        content.Headers.TryAddWithoutValidation("Content-Type", "multipart/form-data; boundary=edge");

        var response = await host.GetTestClient().SendAsync(UploadRequest(content));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("common.validation.invalid_input", (await ReadOnlyErrorAsync(response)).Code);
        Assert.Empty(_log.Calls);
    }

    [Fact]
    public async Task Upload_OverHttpWithAMarkerIdThatIsNoGuid_Answers400AndNamesTheField()
    {
        using var host = await StartHostAsync();
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(Image), "File", "rynok.jpg" },
            { new StringContent("the-first-one"), "MarkerId" },
        };

        var response = await host.GetTestClient().SendAsync(UploadRequest(form));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(("common.validation.invalid_input", "MarkerId"), await ReadOnlyErrorAsync(response));
        Assert.Empty(_log.Calls);
    }

    // The framework refuses these before the action, so the answer has no envelope.
    [Theory]
    [InlineData("application/json")]
    [InlineData("image/jpeg")]
    [InlineData("application/x-www-form-urlencoded")]
    public async Task Upload_OverHttpThatIsNotMultipart_Answers415WithoutABody(string contentType)
    {
        using var host = await StartHostAsync();
        var content = new ByteArrayContent(Image);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);

        var response = await host.GetTestClient().SendAsync(UploadRequest(content));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
        Assert.Empty(_log.Calls);
    }

    [Theory]
    [InlineData(ErrorType.VALIDATION, "photo.format.unsupported", 400)]
    [InlineData(ErrorType.VALIDATION, "photo.marker.invalid", 400)]
    [InlineData(ErrorType.CONFLICT, "photo.marker.limit", 409)]
    [InlineData(ErrorType.CONFLICT, "photo.quota.exceeded", 409)]
    [InlineData(ErrorType.FAILURE, "photo.storage.unavailable", 500)]
    public async Task Upload_WhenTheModuleRefusesTheFile_AnswersWithItsError(ErrorType type, string code, int expected)
    {
        _photos.Failure = PhotoError(type, code);

        var answer = await _exchange.ExecuteAsync(await RunAsync(Upload));

        Assert.Equal(expected, answer.Status);
        Assert.Equal(code, answer.ErrorCode);
        Assert.False(answer.Headers.ContainsKey("Location"));
    }

    [Fact]
    public async Task List_ReturnsThePhotos()
    {
        var answer = await _exchange.ExecuteAsync(await RunAsync(List));

        Assert.Equal(StatusCodes.Status200OK, answer.Status);
        Assert.Equal(PhotoId, answer.Result[0].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task List_WithoutAMarker_AsksForTheWholeGallery()
    {
        await _controller.List(TripId, null, null, Token);

        Assert.Equal(new ServiceCall(List, TripId), _log.Calls[1]);
    }

    [Theory]
    [InlineData(Original, "image/jpeg")]
    [InlineData(Original, "image/heic")]
    [InlineData(Thumbnail, "image/png")]
    public async Task Download_SendsTheBytesWithTheirType_ForTheViewerOnly_AndClosesTheStream(
        string operation,
        string contentType)
    {
        _photos.ContentType = contentType;

        var answer = await _exchange.ExecuteAsync(await RunAsync(operation));

        Assert.Equal(StatusCodes.Status200OK, answer.Status);
        Assert.Equal(Image, answer.Bytes);
        Assert.Equal(contentType, answer.Headers.ContentType);
        Assert.Equal("nosniff", answer.Headers.XContentTypeOptions);
        Assert.Equal(CacheForTheViewerOnly, answer.Headers.CacheControl);
        Assert.False(Assert.Single(_photos.Opened).CanRead);
    }

    // Forbidden: the original of a HEIC photo, which cannot be cleaned, asked for by someone else than the uploader.
    [Theory]
    [InlineData(Original, ErrorType.NOT_FOUND, "photo.not.found", 404)]
    [InlineData(Original, ErrorType.FORBIDDEN, "photo.original.unavailable", 403)]
    [InlineData(Original, ErrorType.FAILURE, "photo.storage.unavailable", 500)]
    [InlineData(Thumbnail, ErrorType.NOT_FOUND, "photo.not.found", 404)]
    [InlineData(Thumbnail, ErrorType.NOT_FOUND, "photo.thumbnail.unavailable", 404)]
    public async Task Download_WhenThePhotoCannotBeOpened_AnswersWithTheError_AndNothingToCache(
        string operation,
        ErrorType type,
        string code,
        int expected)
    {
        _photos.Failure = PhotoError(type, code);

        var answer = await _exchange.ExecuteAsync(await RunAsync(operation));

        Assert.Equal(expected, answer.Status);
        Assert.Equal(code, answer.ErrorCode);
        AssertNoFileHeaders(answer);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AssignMarker_PassesTheMarkerOn_OrNoneToDetach(bool attach)
    {
        Guid? markerId = attach ? MarkerId : null;

        var answer = await _exchange.ExecuteAsync(
            await _controller.AssignMarker(TripId, PhotoId, new AssignMarkerRequest(markerId), Token));

        Assert.Equal(StatusCodes.Status200OK, answer.Status);
        Assert.Equal(PhotoId, answer.Result.GetProperty("id").GetGuid());
        Assert.Equal(new ServiceCall(Assign, TripId, PhotoId, markerId), _log.Calls[1]);
    }

    [Fact]
    public async Task Delete_WhenThePhotoIsDeleted_Answers204WithoutABody()
    {
        var answer = await _exchange.ExecuteAsync(await RunAsync(Delete));

        Assert.Equal(StatusCodes.Status204NoContent, answer.Status);
        Assert.Empty(answer.Bytes);
    }

    // Forbidden: the caller may write the trip, but somebody else uploaded the photo.
    [Theory]
    [InlineData(List, ErrorType.FAILURE, "photo.list.failed", 500)]
    [InlineData(Assign, ErrorType.NOT_FOUND, "photo.not.found", 404)]
    [InlineData(Assign, ErrorType.FORBIDDEN, "photo.access.forbidden", 403)]
    [InlineData(Assign, ErrorType.VALIDATION, "photo.marker.invalid", 400)]
    [InlineData(Assign, ErrorType.CONFLICT, "photo.marker.limit", 409)]
    [InlineData(Delete, ErrorType.NOT_FOUND, "photo.not.found", 404)]
    [InlineData(Delete, ErrorType.FORBIDDEN, "photo.access.forbidden", 403)]
    public async Task Action_WhenTheServiceFails_AnswersWithItsError(
        string operation,
        ErrorType type,
        string code,
        int expected)
    {
        _photos.Failure = PhotoError(type, code);

        var answer = await _exchange.ExecuteAsync(await RunAsync(operation));

        Assert.Equal(expected, answer.Status);
        Assert.Equal(code, answer.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task List_OverHttp_NeedsNoLogin_AndTakesTheMarkerAndTheTokenFromTheAddress(bool signedIn)
    {
        Guid? userId = signedIn ? UserId : null;
        using var host = await StartHostAsync();

        var response = await host.GetTestClient().SendAsync(
            ApiTestHost.Get($"/api/trips/{TripId}/photos?markerId={MarkerId}&shareToken={ShareToken}", userId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            new object[] { new TripAccessRequest(TripId, userId, ShareToken, TripAccessKind.Read), ExpectedCall(List) },
            _log.Calls);
    }

    [Theory]
    [InlineData("file", Original)]
    [InlineData("thumbnail", Thumbnail)]
    public async Task Download_OverHttpWithoutALogin_SendsTheFileForTheShareToken(string path, string operation)
    {
        using var host = await StartHostAsync();

        var response = await host.GetTestClient().SendAsync(
            ApiTestHost.Get($"/api/trips/{TripId}/photos/{PhotoId}/{path}?shareToken={ShareToken}"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Image, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal("image/jpeg", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.True(response.Headers.CacheControl?.Private);
        Assert.Equal(TimeSpan.FromHours(1), response.Headers.CacheControl?.MaxAge);
        Assert.Equal(
            new object[] { new TripAccessRequest(TripId, null, ShareToken, TripAccessKind.Read), ExpectedCall(operation) },
            _log.Calls);
    }

    private static void AssertNoFileHeaders(ClientAnswer answer)
    {
        Assert.False(answer.Headers.ContainsKey("Cache-Control"));
        Assert.False(answer.Headers.ContainsKey("X-Content-Type-Options"));
    }

    private static Error PhotoError(ErrorType type, string code) =>
        type switch
        {
            ErrorType.VALIDATION => Error.Validation(code, "Message"),
            ErrorType.NOT_FOUND => Error.NotFound(code, "Message"),
            ErrorType.FORBIDDEN => Error.Forbidden(code, "Message"),
            ErrorType.CONFLICT => Error.Conflict(code, "Message"),
            ErrorType.FAILURE => Error.Failure(code, "Message"),
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };

    private static HttpRequestMessage UploadRequest(HttpContent content)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/trips/{TripId}/photos") { Content = content };
        request.Headers.Add(ApiTestHost.UserHeader, UserId.ToString());
        return request;
    }

    private static async Task<(string Code, string? Field)> ReadOnlyErrorAsync(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var error = Assert.Single(body.RootElement.GetProperty("errors").EnumerateArray());
        return (error.GetProperty("code").GetString()!, error.GetProperty("invalidField").GetString());
    }

    // Unreadable input is answered as in Program.cs.
    private Task<IHost> StartHostAsync() =>
        ApiTestHost.StartAsync(services =>
        {
            services.Configure<ApiBehaviorOptions>(options =>
                options.InvalidModelStateResponseFactory = ModelStateToEnvelopeMapper.ToBadRequest);
            services.AddSingleton<ITripAccess>(_access);
            services.AddSingleton<IPhotoService>(_photos);
        });

    private static ServiceCall ExpectedCall(string operation) =>
        operation switch
        {
            Upload => new ServiceCall(Upload, TripId),
            List => new ServiceCall(List, TripId, Argument: MarkerId),
            Original => new ServiceCall(Open, TripId, PhotoId, PhotoVariant.Original),
            Thumbnail => new ServiceCall(Open, TripId, PhotoId, PhotoVariant.Thumbnail),
            Assign => new ServiceCall(Assign, TripId, PhotoId, MarkerId),
            Delete => new ServiceCall(Delete, TripId, PhotoId),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

    private async Task<IResult> RunAsync(string operation) =>
        operation switch
        {
            Upload => await _controller.Upload(TripId, Form(), Token),
            List => await _controller.List(TripId, MarkerId, ShareToken, Token),
            Original => await _controller.GetFile(TripId, PhotoId, ShareToken, Token),
            Thumbnail => await _controller.GetThumbnail(TripId, PhotoId, ShareToken, Token),
            Assign => await _controller.AssignMarker(TripId, PhotoId, new AssignMarkerRequest(MarkerId), Token),
            Delete => await _controller.Delete(TripId, PhotoId, Token),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

    private static UploadPhotoForm Form() =>
        new()
        {
            File = new FormFile(new MemoryStream(Image), 0, Image.Length, "File", "rynok.jpg"),
            MarkerId = MarkerId,
        };

    private sealed record ReceivedUpload(string FileName, long Length, Guid? MarkerId, byte[] Content);

    private sealed class FakePhotos : IPhotoService
    {
        private static readonly PhotoDto Photo = new(
            PhotoId,
            TripId,
            MarkerId,
            "rynok.jpg",
            "image/jpeg",
            7,
            1,
            1,
            null,
            null,
            null,
            true,
            DateTimeOffset.UnixEpoch);

        private readonly CallLog _log;

        public FakePhotos(CallLog log)
        {
            _log = log;
        }

        public Error? Failure { get; set; }

        public string ContentType { get; set; } = "image/jpeg";

        public List<ReceivedUpload> Uploads { get; } = [];

        public List<Stream> Opened { get; } = [];

        public async Task<Result<PhotoDto, Error>> UploadAsync(
            Guid tripId,
            PhotoUploadRequest request,
            CancellationToken ct)
        {
            // The stream is only readable while the call lasts.
            using var content = new MemoryStream();
            await request.Content.CopyToAsync(content, ct);
            Uploads.Add(new ReceivedUpload(request.FileName, request.Length, request.MarkerId, content.ToArray()));

            return await Answer(new ServiceCall(Upload, tripId), Photo, ct);
        }

        public Task<Result<IReadOnlyList<PhotoDto>, Error>> ListAsync(
            Guid tripId,
            Guid? markerId,
            CancellationToken ct) =>
            Answer<IReadOnlyList<PhotoDto>>(new ServiceCall(List, tripId, Argument: markerId), [Photo], ct);

        public Task<Result<PhotoContent, Error>> OpenAsync(
            Guid tripId,
            Guid photoId,
            PhotoVariant variant,
            CancellationToken ct)
        {
            var stream = new MemoryStream(Image, writable: false);
            if (Failure is null)
            {
                Opened.Add(stream);
            }

            return Answer(new ServiceCall(Open, tripId, photoId, variant), new PhotoContent(stream, ContentType), ct);
        }

        public Task<Result<PhotoDto, Error>> AssignMarkerAsync(
            Guid tripId,
            Guid photoId,
            Guid? markerId,
            CancellationToken ct) =>
            Answer(new ServiceCall(Assign, tripId, photoId, markerId), Photo, ct);

        public Task<UnitResult<Error>> DeleteAsync(Guid tripId, Guid photoId, CancellationToken ct)
        {
            _log.Add(new ServiceCall(TripPhotosControllerTests.Delete, tripId, photoId), ct);
            return Task.FromResult(Failure is { } error ? UnitResult.Failure(error) : UnitResult.Success<Error>());
        }

        private Task<Result<T, Error>> Answer<T>(ServiceCall call, T value, CancellationToken ct)
        {
            _log.Add(call, ct);
            return Task.FromResult(Failure is { } error
                ? Result.Failure<T, Error>(error)
                : Result.Success<T, Error>(value));
        }
    }
}
