using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TripTracker.SharedKernel.TripTracker.Photos;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.Web.Components;
using TripTracker.Web.Models;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Components;

/// <summary>The grid of thumbnails on the page of a trip.</summary>
public sealed class PhotoGalleryTests : IAsyncLifetime
{
    // Rendering MudBlazor for the first time is slow; the default of one second is too short on a cold run.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly BunitContext _context = new();
    private readonly FakeApiClient _api = new();
    private readonly List<PhotoDto> _chosen = [];

    public PhotoGalleryTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddMudServices();
        _context.Services.AddSingleton<IApiClient>(_api);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    // MudBlazor registers services that can only be disposed asynchronously.
    public async Task DisposeAsync() => await _context.DisposeAsync();

    [Fact]
    public async Task PhotoGallery_PhotosOnTheWay_ShowsASpinnerAndNoGrid()
    {
        var answer = new TaskCompletionSource<ApiResult<IReadOnlyList<PhotoDto>>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _api.PhotosAnswer = answer.Task;

        var gallery = Render();

        Assert.Equal("Loading the photos", gallery.Find("[role=progressbar]").GetAttribute("aria-label"));
        Assert.Empty(gallery.FindAll("button"));

        await gallery.InvokeAsync(() => answer.SetResult(Photos(TestPhotos.Photo())));
        gallery.WaitForAssertion(() => Assert.Single(gallery.FindAll("button")), Patience);
        Assert.Empty(gallery.FindAll("[role=progressbar]"));
    }

    [Fact]
    public void PhotoGallery_NoPhotos_SaysSo()
    {
        var gallery = Render();

        Assert.Contains("No photos yet", gallery.Markup, StringComparison.Ordinal);
        Assert.Empty(gallery.FindAll("button"));
        Assert.Empty(_api.ThumbnailRequests);
    }

    [Fact]
    public void PhotoGallery_Loaded_AsksForThePhotosOfTheTripAndEachThumbnail()
    {
        var first = TestPhotos.Photo("IMG_1.jpg");
        var second = TestPhotos.Photo("IMG_2.jpg");
        _api.PhotosResult = Photos(first, second);

        Render();

        Assert.Equal([TestPhotos.TripId], _api.PhotoRequests);
        Assert.Equal([(TestPhotos.TripId, first.Id), (TestPhotos.TripId, second.Id)], _api.ThumbnailRequests);
    }

    [Fact]
    public void PhotoGallery_Loaded_ShowsEachPhotoAsAButtonWithAnImageAndAName()
    {
        var photo = TestPhotos.Photo("IMG_0001.jpg");
        _api.PhotosResult = Photos(photo);

        var gallery = Render();

        var button = Assert.Single(gallery.FindAll("button"));
        Assert.Equal("button", button.GetAttribute("type"));
        Assert.Equal("Show the place of IMG_0001.jpg on the map", button.GetAttribute("aria-label"));
        var image = Assert.Single(button.QuerySelectorAll("img"));
        Assert.Equal(TestPhotos.Thumbnail(photo.Id).DataUrl, image.GetAttribute("src"));
        Assert.Equal("Photo IMG_0001.jpg", image.GetAttribute("alt"));
        Assert.Equal("IMG_0001.jpg", gallery.Find(".photo-caption").TextContent);
        Assert.Equal("IMG_0001.jpg", gallery.Find(".photo-caption").GetAttribute("title"));
    }

    [Fact]
    public void PhotoGallery_FileNameWithMarkup_IsShownAsText()
    {
        _api.PhotosResult = Photos(TestPhotos.Photo("<b onclick=x>evil</b>.jpg"));

        var gallery = Render();

        Assert.Empty(gallery.FindAll(".photo-caption b"));
        Assert.Equal("<b onclick=x>evil</b>.jpg", gallery.Find(".photo-caption").TextContent);
    }

    [Fact]
    public void PhotoGallery_PhotoWithoutThumbnail_SaysSoAndAsksForNothing()
    {
        var heic = TestPhotos.Photo("IMG_9.heic", hasThumbnail: false, contentType: "image/heic");
        _api.PhotosResult = Photos(heic);

        var gallery = Render();

        Assert.Equal("Preview unavailable", gallery.Find(".photo-placeholder").TextContent);
        Assert.Empty(gallery.FindAll("img"));
        Assert.Empty(_api.ThumbnailRequests);

        // It can still be chosen: its place does not depend on the picture.
        Assert.Equal("Show the place of IMG_9.heic on the map", gallery.Find("button").GetAttribute("aria-label"));
    }

    [Fact]
    public void PhotoGallery_OneThumbnailFails_OnlyThatTileSaysSo()
    {
        var good = TestPhotos.Photo("IMG_1.jpg");
        var bad = TestPhotos.Photo("IMG_2.jpg");
        var also = TestPhotos.Photo("IMG_3.jpg");
        _api.PhotosResult = Photos(good, bad, also);
        _api.ThumbnailAnswer = id => id == bad.Id
            ? Task.FromResult(ApiResult<PhotoThumbnail>.Failure(
                [new ApiError("photo.file.missing", "Object tt/9f2e/thumbnail is not in the bucket", ErrorType.NOT_FOUND)]))
            : Task.FromResult(ApiResult<PhotoThumbnail>.Success(TestPhotos.Thumbnail(id)));

        var gallery = Render();

        Assert.Equal(3, gallery.FindAll("button").Count);
        Assert.Equal(2, gallery.FindAll("img").Count);
        Assert.Equal("Preview unavailable", Assert.Single(gallery.FindAll(".photo-placeholder")).TextContent);
        Assert.DoesNotContain("bucket", gallery.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("photo.file.missing", gallery.Markup, StringComparison.Ordinal);
        Assert.Empty(gallery.FindAll("[role=alert]"));
    }

    [Theory]
    [InlineData("client.network.unreachable", ErrorType.FAILURE)]
    [InlineData("client.photo.too.large", ErrorType.FAILURE)]
    [InlineData("client.photo.unsupported", ErrorType.FAILURE)]
    [InlineData("client.auth.required", ErrorType.UNAUTHORIZED)]
    [InlineData("server.internal", ErrorType.INTERNAL)]
    public void PhotoGallery_ThumbnailFailsForAnyReason_ShowsTheSameFixedText(string code, ErrorType type)
    {
        _api.PhotosResult = Photos(TestPhotos.Photo());
        _api.ThumbnailAnswer = _ => Task.FromResult(
            ApiResult<PhotoThumbnail>.Failure([new ApiError(code, "Stack trace at Photos.Service.Open", type)]));

        var gallery = Render();

        Assert.Equal("Preview unavailable", gallery.Find(".photo-placeholder").TextContent);
        Assert.DoesNotContain("Stack trace", gallery.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void PhotoGallery_ThumbnailOnTheWay_TileSaysSoUntilItArrives()
    {
        var photo = TestPhotos.Photo();
        var answer = new TaskCompletionSource<ApiResult<PhotoThumbnail>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _api.PhotosResult = Photos(photo);
        _api.ThumbnailAnswer = _ => answer.Task;

        var gallery = Render();

        Assert.Equal("Loading preview…", gallery.Find(".photo-placeholder").TextContent);
        Assert.Empty(gallery.FindAll("img"));
        Assert.Single(gallery.FindAll("button"));
    }

    [Fact]
    public void PhotoGallery_ListFails_ShowsAFixedMessageAndTryAgain()
    {
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Failure(
            [new ApiError("photo.storage.unavailable", "Connection to minio:9000 refused", ErrorType.FAILURE)]);

        var gallery = Render();

        var alert = gallery.Find("[role=alert]");
        Assert.Contains("The photos could not be loaded.", alert.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("minio", gallery.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("photo.storage.unavailable", gallery.Markup, StringComparison.Ordinal);
        Assert.Equal("Try again", gallery.Find("button").TextContent.Trim());
        Assert.Empty(gallery.FindAll("img"));
    }

    [Fact]
    public void PhotoGallery_TryAgain_AsksAgainAndShowsThePhotos()
    {
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Failure(
            [new ApiError("client.network.unreachable", "offline", ErrorType.FAILURE)]);
        var gallery = Render();
        _api.PhotosResult = Photos(TestPhotos.Photo("IMG_1.jpg"));

        gallery.Find("button").Click();

        gallery.WaitForAssertion(() => Assert.Single(gallery.FindAll("img")), Patience);
        Assert.Empty(gallery.FindAll("[role=alert]"));
        Assert.Equal(2, _api.PhotoRequests.Count);
    }

    [Fact]
    public void PhotoGallery_MoreThanTheLimit_ShowsTheFirstOnesAndSaysHowMany()
    {
        var all = Enumerable.Range(1, PhotoGallery.MaxPhotos + 6)
            .Select(number => TestPhotos.Photo($"IMG_{number}.jpg"))
            .ToArray();
        _api.PhotosResult = Photos(all);

        var gallery = Render();

        Assert.Equal(PhotoGallery.MaxPhotos, gallery.FindAll("button").Count);
        Assert.Equal("IMG_1.jpg", gallery.FindAll(".photo-caption")[0].TextContent);
        Assert.Equal($"IMG_{PhotoGallery.MaxPhotos}.jpg", gallery.FindAll(".photo-caption")[^1].TextContent);
        Assert.Equal("Showing the first 24 of 30 photos.", gallery.Find("[role=status]").TextContent.Trim());
        Assert.Equal(PhotoGallery.MaxPhotos, _api.ThumbnailRequests.Count);
        Assert.DoesNotContain(_api.ThumbnailRequests, request => request.PhotoId == all[^1].Id);
    }

    [Fact]
    public void PhotoGallery_ExactlyTheLimit_SaysNothingAboutALimit()
    {
        _api.PhotosResult = Photos(Enumerable.Range(1, PhotoGallery.MaxPhotos)
            .Select(number => TestPhotos.Photo($"IMG_{number}.jpg"))
            .ToArray());

        var gallery = Render();

        Assert.Equal(PhotoGallery.MaxPhotos, gallery.FindAll("button").Count);
        Assert.Empty(gallery.FindAll("[role=status]"));
    }

    [Fact]
    public async Task PhotoGallery_ManyPhotos_AsksForAtMostFourThumbnailsAtATime()
    {
        var all = Enumerable.Range(1, 10).Select(number => TestPhotos.Photo($"IMG_{number}.jpg")).ToArray();
        _api.PhotosResult = Photos(all);
        var pending = new Dictionary<Guid, TaskCompletionSource<ApiResult<PhotoThumbnail>>>();
        var mostAtOnce = 0;
        var completed = 0;
        _api.ThumbnailAnswer = id =>
        {
            var answer = new TaskCompletionSource<ApiResult<PhotoThumbnail>>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            pending[id] = answer;
            mostAtOnce = Math.Max(mostAtOnce, pending.Count - completed);
            return answer.Task;
        };

        var gallery = Render();

        Assert.Equal(PhotoGallery.MaxParallelRequests, _api.ThumbnailRequests.Count);

        foreach (var photo in all)
        {
            var expected = Math.Min(all.Length, completed + 1 + PhotoGallery.MaxParallelRequests);

            // The count changes on the page's own thread, before the next request can start.
            await gallery.InvokeAsync(() =>
            {
                completed++;
                pending[photo.Id].SetResult(ApiResult<PhotoThumbnail>.Success(TestPhotos.Thumbnail(photo.Id)));
            });
            await WaitForRequestsAsync(expected);
        }

        gallery.WaitForAssertion(() => Assert.Equal(all.Length, gallery.FindAll("img").Count), Patience);
        Assert.Equal(PhotoGallery.MaxParallelRequests, mostAtOnce);
    }

    [Fact]
    public void PhotoGallery_PhotoChosen_RaisesTheCallbackWithThatPhoto()
    {
        var first = TestPhotos.Photo("IMG_1.jpg", latitude: 49.84, longitude: 24.03);
        var second = TestPhotos.Photo("IMG_2.jpg");
        _api.PhotosResult = Photos(first, second);
        var gallery = Render();

        gallery.FindAll("button")[1].Click();

        Assert.Equal([second], _chosen);
    }

    [Fact]
    public void PhotoGallery_SamePhotoChosenAgain_RaisesTheCallbackAgain()
    {
        _api.PhotosResult = Photos(TestPhotos.Photo());
        var gallery = Render();

        gallery.Find("button").Click();
        gallery.Find("button").Click();

        Assert.Equal(2, _chosen.Count);
        Assert.Equal(_chosen[0], _chosen[1]);
    }

    [Fact]
    public void PhotoGallery_PhotoChosen_MarksOnlyThatOneInWordsAndInTheAttribute()
    {
        _api.PhotosResult = Photos(TestPhotos.Photo("IMG_1.jpg"), TestPhotos.Photo("IMG_2.jpg"));
        var gallery = Render();
        Assert.All(gallery.FindAll("button"), button => Assert.Equal("false", button.GetAttribute("aria-pressed")));
        Assert.Empty(gallery.FindAll(".photo-selected"));

        gallery.FindAll("button")[0].Click();

        Assert.Equal(["true", "false"], gallery.FindAll("button").Select(button => button.GetAttribute("aria-pressed")));
        Assert.Equal("Selected", Assert.Single(gallery.FindAll(".photo-selected")).TextContent);
        Assert.Single(gallery.FindAll("li")[0].QuerySelectorAll(".photo-selected"));

        gallery.FindAll("button")[1].Click();

        Assert.Equal(["false", "true"], gallery.FindAll("button").Select(button => button.GetAttribute("aria-pressed")));
        Assert.Single(gallery.FindAll("li")[1].QuerySelectorAll(".photo-selected"));
        Assert.Single(gallery.FindAll(".photo-selected"));
    }

    [Fact]
    public async Task PhotoGallery_RemovedWhileTheListIsOnTheWay_AsksForNoThumbnails()
    {
        var answer = new TaskCompletionSource<ApiResult<IReadOnlyList<PhotoDto>>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _api.PhotosAnswer = answer.Task;
        var gallery = Render();

        await _context.DisposeComponentsAsync();
        await gallery.InvokeAsync(() => answer.SetResult(Photos(TestPhotos.Photo())));
        await Task.Delay(50);

        Assert.Empty(_api.ThumbnailRequests);
    }

    [Fact]
    public async Task PhotoGallery_Removed_CancelsTheCallsInFlight()
    {
        _api.PhotosResult = Photos(TestPhotos.Photo());
        _api.ThumbnailAnswer = _ => new TaskCompletionSource<ApiResult<PhotoThumbnail>>().Task;
        Render();
        Assert.False(Assert.Single(_api.PhotoTokens).IsCancellationRequested);
        Assert.False(Assert.Single(_api.ThumbnailTokens).IsCancellationRequested);

        await _context.DisposeComponentsAsync();

        Assert.True(_api.PhotoTokens[0].IsCancellationRequested);
        Assert.True(_api.ThumbnailTokens[0].IsCancellationRequested);
    }

    // A request that is not answered yet changes nothing on the page, so there is no render to wait for.
    private async Task WaitForRequestsAsync(int expected)
    {
        var until = DateTime.UtcNow + Patience;
        while (_api.ThumbnailRequests.Count != expected && DateTime.UtcNow < until)
        {
            await Task.Delay(10);
        }

        Assert.Equal(expected, _api.ThumbnailRequests.Count);
    }

    private IRenderedComponent<PhotoGallery> Render() =>
        _context.Render<PhotoGallery>(parameters => parameters
            .Add(g => g.TripId, TestPhotos.TripId)
            .Add(g => g.OnSelected, EventCallback.Factory.Create<PhotoDto>(this, photo => _chosen.Add(photo))));

    private static ApiResult<IReadOnlyList<PhotoDto>> Photos(params PhotoDto[] photos) =>
        ApiResult<IReadOnlyList<PhotoDto>>.Success(photos);
}
