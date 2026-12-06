using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TripTracker.SharedKernel.TripTracker.Markers;
using TripTracker.SharedKernel.TripTracker.Photos;
using TripTracker.Web.Components;
using TripTracker.Web.Models;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Components;

/// <summary>What choosing a photo does: the place on the map and the words that say so.</summary>
public sealed class TripPhotosTests : IAsyncLifetime
{
    private static readonly MarkerDto Hostel = TestTrips.Marker("Hostel", MarkerCategory.Lodging, null);

    private readonly BunitContext _context = new();
    private readonly FakeApiClient _api = new();
    private readonly List<MapPlace> _shown = [];
    private int _cleared;

    public TripPhotosTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddMudServices();
        _context.Services.AddSingleton<IApiClient>(_api);
    }

    private bool MapCanShow { get; set; } = true;

    public Task InitializeAsync() => Task.CompletedTask;

    // MudBlazor registers services that can only be disposed asynchronously.
    public async Task DisposeAsync() => await _context.DisposeAsync();

    [Fact]
    public void TripPhotos_NothingChosen_HasAnEmptyLiveRegionReadyForTheFirstChange()
    {
        var photos = Render(TestPhotos.Photo());

        var region = photos.Find(".photo-place");
        Assert.Equal("polite", region.GetAttribute("aria-live"));
        Assert.Equal("true", region.GetAttribute("aria-atomic"));
        Assert.Equal(string.Empty, region.TextContent);
        Assert.Empty(_shown);
    }

    [Fact]
    public void TripPhotos_PhotoWithCoordinates_ShowsThatPlaceAndSaysSo()
    {
        var photos = Render(TestPhotos.Photo("IMG_1.jpg", latitude: 49.84, longitude: 24.03));

        photos.Find("button").Click();

        Assert.Equal([new MapPlace(49.84, 24.03, "IMG_1.jpg", "Where the photo was taken", null)], _shown);
        Assert.Equal("Showing the place of IMG_1.jpg on the map", photos.Find(".photo-place").TextContent);
    }

    [Fact]
    public void TripPhotos_PhotoOfAMarker_ShowsTheMarkerWithoutATemporaryOne()
    {
        var photos = Render(TestPhotos.Photo("IMG_2.jpg", Hostel.Id));

        photos.Find("button").Click();

        var place = Assert.Single(_shown);
        Assert.Equal(0, place.MarkerIndex);
        Assert.Equal("Hostel", place.Title);
        Assert.Equal("Showing the place of IMG_2.jpg on the map", photos.Find(".photo-place").TextContent);
    }

    [Fact]
    public void TripPhotos_PhotoWithoutAPlace_SaysSoWithoutAnErrorAndClearsTheMap()
    {
        var photos = Render(TestPhotos.Photo("IMG_3.jpg"));

        photos.Find("button").Click();

        Assert.Equal("Location unknown for IMG_3.jpg", photos.Find(".photo-place").TextContent);
        Assert.Empty(photos.FindAll("[role=alert]"));
        Assert.Empty(_shown);
        Assert.Equal(1, _cleared);
    }

    [Fact]
    public void TripPhotos_PhotoOfAMarkerThatIsNotLoaded_IsLocationUnknown()
    {
        var photos = Render([TestPhotos.Photo("IMG_4.jpg", Hostel.Id)], markers: []);

        photos.Find("button").Click();

        Assert.Equal("Location unknown for IMG_4.jpg", photos.Find(".photo-place").TextContent);
        Assert.Empty(_shown);
    }

    [Fact]
    public void TripPhotos_MapCannotShowIt_SaysSoInsteadOfFailing()
    {
        MapCanShow = false;
        var photos = Render(TestPhotos.Photo("IMG_5.jpg", latitude: 49.84, longitude: 24.03));

        photos.Find("button").Click();

        Assert.Equal(
            "The map is not available, so the place of IMG_5.jpg cannot be shown",
            photos.Find(".photo-place").TextContent);
        Assert.Empty(photos.FindAll("[role=alert]"));
    }

    [Fact]
    public void TripPhotos_NoMapAtAll_SaysSoInsteadOfFailing()
    {
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Success([
            TestPhotos.Photo("IMG_6.jpg", latitude: 49.84, longitude: 24.03),
            TestPhotos.Photo("IMG_7.jpg"),
        ]);
        var photos = _context.Render<TripPhotos>(parameters => parameters.Add(p => p.TripId, TestPhotos.TripId));

        photos.FindAll("button")[0].Click();
        Assert.Equal(
            "The map is not available, so the place of IMG_6.jpg cannot be shown",
            photos.Find(".photo-place").TextContent);

        photos.FindAll("button")[1].Click();
        Assert.Equal("Location unknown for IMG_7.jpg", photos.Find(".photo-place").TextContent);
    }

    [Fact]
    public void TripPhotos_ChoosingAnotherPhoto_ReplacesTheWords()
    {
        var photos = Render(
            TestPhotos.Photo("IMG_1.jpg", latitude: 49.84, longitude: 24.03),
            TestPhotos.Photo("IMG_2.jpg"));

        photos.FindAll("button")[0].Click();
        photos.FindAll("button")[1].Click();

        Assert.Equal("Location unknown for IMG_2.jpg", photos.Find(".photo-place").TextContent);
        Assert.Single(_shown);
        Assert.Equal(1, _cleared);
    }

    [Fact]
    public void TripPhotos_SamePhotoChosenAgain_ShowsItAgain()
    {
        var photos = Render(TestPhotos.Photo("IMG_1.jpg", latitude: 49.84, longitude: 24.03));

        photos.Find("button").Click();
        photos.Find("button").Click();

        Assert.Equal(2, _shown.Count);
        Assert.Equal(_shown[0], _shown[1]);
    }

    [Fact]
    public void TripPhotos_FileNameWithMarkup_IsWrittenAsText()
    {
        var photos = Render(TestPhotos.Photo("<i>x</i>.jpg"));

        photos.Find("button").Click();

        Assert.Empty(photos.Find(".photo-place").QuerySelectorAll("i"));
        Assert.Equal("Location unknown for <i>x</i>.jpg", photos.Find(".photo-place").TextContent);
    }

    private IRenderedComponent<TripPhotos> Render(params PhotoDto[] photos) => Render(photos, [Hostel]);

    private IRenderedComponent<TripPhotos> Render(PhotoDto[] photos, MarkerDto[] markers)
    {
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Success(photos);
        return _context.Render<TripPhotos>(parameters => parameters
            .Add(p => p.TripId, TestPhotos.TripId)
            .Add(p => p.Markers, markers)
            .Add(p => p.ShowPlace, place =>
            {
                _shown.Add(place);
                return ValueTask.FromResult(MapCanShow);
            })
            .Add(p => p.ClearPlace, () =>
            {
                _cleared++;
                return ValueTask.FromResult(true);
            }));
    }
}
