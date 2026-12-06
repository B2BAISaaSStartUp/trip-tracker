using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TripTracker.SharedKernel.TripTracker.Markers;
using TripTracker.SharedKernel.TripTracker.Photos;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Tracking;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Web.Components;
using TripTracker.Web.Models;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Components;

/// <summary>What the pages that show a trip do not cover themselves.</summary>
public sealed class TripOverviewTests : IAsyncLifetime
{
    private readonly BunitContext _context = new();
    private readonly FakeApiClient _api = new();
    private readonly FakeMapRenderer _maps = new();

    public TripOverviewTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddMudServices();
        _context.Services.AddSingleton<IApiClient>(_api);
        _context.Services.AddSingleton<IMapRenderer>(_maps);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    // MudBlazor registers services that can only be disposed asynchronously.
    public async Task DisposeAsync() => await _context.DisposeAsync();

    [Fact]
    public void TripOverview_PhotosNotRequested_ShowsNoPhotosAndAsksForNone()
    {
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Success([TestPhotos.Photo()]);

        var overview = RenderOverview(showPhotos: null);

        Assert.DoesNotContain(overview.FindAll("h2"), heading => heading.TextContent.Trim() == "Photos");
        Assert.Empty(overview.FindAll(".photo-grid"));
        Assert.Empty(_api.PhotoRequests);
        Assert.Empty(_api.ThumbnailRequests);
    }

    [Fact]
    public void TripOverview_PhotosOff_AsksForNone()
    {
        var overview = RenderOverview(showPhotos: false);

        Assert.Empty(overview.FindAll(".photo-grid"));
        Assert.Empty(_api.PhotoRequests);
    }

    [Fact]
    public void TripOverview_PhotosOn_ShowsTheGalleryOfTheTrip()
    {
        var photo = TestPhotos.Photo();
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Success([photo]);

        var overview = RenderOverview(showPhotos: true);

        Assert.Contains(overview.FindAll("h2"), heading => heading.TextContent.Trim() == "Photos");
        Assert.Equal([TestPhotos.TripId], _api.PhotoRequests);
        Assert.Single(overview.FindAll(".photo-grid button"));
    }

    [Fact]
    public async Task TripOverview_PhotosChosenOneAfterAnother_NeverDrawsTheMapAgain()
    {
        var hostel = TestTrips.Marker("Hostel", MarkerCategory.Lodging, null);
        _api.RouteResult = ApiResult<IReadOnlyList<TrackPointDto>>.Success(
            [TestTrips.Point(49.84, 24.03), TestTrips.Point(49.85, 24.04)]);
        _api.MarkersResult = ApiResult<IReadOnlyList<MarkerDto>>.Success([hostel]);
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Success([
            TestPhotos.Photo("IMG_1.jpg", latitude: 49.9, longitude: 24.1),
            TestPhotos.Photo("IMG_2.jpg", hostel.Id),
            TestPhotos.Photo("IMG_3.jpg"),
        ]);
        var overview = RenderOverview(showPhotos: true);
        var map = Assert.Single(_maps.Maps);
        var mapRenders = overview.FindComponent<TripMap>().RenderCount;

        foreach (var index in new[] { 0, 1, 2, 0, 0, 1 })
        {
            await overview.InvokeAsync(() => overview.FindAll(".photo-grid button")[index].Click());
        }

        // The same map all along: drawn once, not removed, and the places went to it.
        Assert.Single(_maps.Maps);
        Assert.Same(map, _maps.Maps[0]);
        Assert.Equal(0, map.Disposals);
        Assert.Equal(
            [("IMG_1.jpg", (int?)null), ("Hostel", 0), ("IMG_1.jpg", null), ("IMG_1.jpg", null), ("Hostel", 0)],
            map.Places.Select(place => (place.Title, place.MarkerIndex)));
        Assert.Equal(1, map.PlaceClears);
        Assert.Single(_maps.Maps[0].Markers);

        // Choosing a photo renders the photos only: the map component does not render again.
        Assert.Equal(mapRenders, overview.FindComponent<TripMap>().RenderCount);
        Assert.Single(overview.FindAll(".photo-grid button[aria-pressed=true]"));
    }

    [Fact]
    public void TripOverview_PhotoWithCoordinatesButNoMarker_GetsATemporaryPlaceAndNoNewMarker()
    {
        _api.RouteResult = ApiResult<IReadOnlyList<TrackPointDto>>.Success([TestTrips.Point(49.84, 24.03)]);
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Success([
            TestPhotos.Photo("IMG_1.jpg", latitude: 49.9, longitude: 24.1),
        ]);
        var overview = RenderOverview(showPhotos: true);

        overview.Find(".photo-grid button").Click();

        var map = Assert.Single(_maps.Maps);
        Assert.Equal(new MapPlace(49.9, 24.1, "IMG_1.jpg", "Where the photo was taken", null), Assert.Single(map.Places));
        Assert.Empty(map.Markers);
        Assert.Empty(overview.FindAll(".markers-table tbody tr"));
    }

    [Fact]
    public async Task TripOverview_Removed_TakesTheMapAndItsTemporaryMarkerAway()
    {
        _api.RouteResult = ApiResult<IReadOnlyList<TrackPointDto>>.Success([TestTrips.Point(49.84, 24.03)]);
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Success([
            TestPhotos.Photo("IMG_1.jpg", latitude: 49.9, longitude: 24.1),
        ]);
        var overview = RenderOverview(showPhotos: true);
        overview.Find(".photo-grid button").Click();

        await _context.DisposeComponentsAsync();

        Assert.Equal(1, Assert.Single(_maps.Maps).Disposals);
    }

    [Fact]
    public void TripOverview_NoRouteAndNoMarkers_SaysThereIsNoMapInsteadOfFailing()
    {
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Success([
            TestPhotos.Photo("IMG_1.jpg", latitude: 49.9, longitude: 24.1),
            TestPhotos.Photo("IMG_2.jpg"),
        ]);
        var overview = RenderOverview(showPhotos: true);

        overview.FindAll(".photo-grid button")[0].Click();
        Assert.Equal(
            "The map is not available, so the place of IMG_1.jpg cannot be shown",
            overview.Find(".photo-place").TextContent);

        overview.FindAll(".photo-grid button")[1].Click();
        Assert.Equal("Location unknown for IMG_2.jpg", overview.Find(".photo-place").TextContent);
        Assert.Empty(_maps.Maps);
        Assert.Empty(overview.FindAll("[role=alert]"));
    }

    [Fact]
    public void TripOverview_MapCouldNotBeDrawn_SaysSoInsteadOfFailing()
    {
        _maps.Fails = true;
        _api.RouteResult = ApiResult<IReadOnlyList<TrackPointDto>>.Success([TestTrips.Point(49.84, 24.03)]);
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Success([
            TestPhotos.Photo("IMG_1.jpg", latitude: 49.9, longitude: 24.1),
        ]);
        var overview = RenderOverview(showPhotos: true);

        overview.Find(".photo-grid button").Click();

        Assert.Contains("The map is not available", overview.Find(".photo-place").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void TripOverview_MarkersCouldNotBeLoaded_PhotoOfAMarkerIsLocationUnknown()
    {
        var hostel = TestTrips.Marker("Hostel", MarkerCategory.Lodging, null);
        _api.RouteResult = ApiResult<IReadOnlyList<TrackPointDto>>.Success([TestTrips.Point(49.84, 24.03)]);
        _api.MarkersResult = ApiResult<IReadOnlyList<MarkerDto>>.Failure(
            [new ApiError("db.broken", "Npgsql", ErrorType.INTERNAL)]);
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Success([TestPhotos.Photo("IMG_1.jpg", hostel.Id)]);
        var overview = RenderOverview(showPhotos: true);

        overview.Find(".photo-grid button").Click();

        Assert.Equal("Location unknown for IMG_1.jpg", overview.Find(".photo-place").TextContent);
        Assert.Empty(Assert.Single(_maps.Maps).Places);
    }

    private IRenderedComponent<TripOverview> RenderOverview(bool? showPhotos) =>
        _context.Render<TripOverview>(parameters =>
        {
            parameters
                .Add(o => o.TripId, TestPhotos.TripId)
                .Add(o => o.StartDate, new DateOnly(2026, 7, 1))
                .Add(o => o.EndDate, new DateOnly(2026, 7, 9));
            if (showPhotos is { } value)
            {
                parameters.Add(o => o.ShowPhotos, value);
            }
        });

    [Fact]
    public async Task TripOverview_RemovedWhileLoading_CancelsTheCallsAndDrawsNoMap()
    {
        var route = new TaskCompletionSource<ApiResult<IReadOnlyList<TrackPointDto>>>();
        _api.RouteAnswer = route.Task;
        var overview = _context.Render<TripOverview>(parameters => parameters
            .Add(o => o.TripId, Guid.NewGuid())
            .Add(o => o.StartDate, new DateOnly(2026, 7, 1))
            .Add(o => o.EndDate, new DateOnly(2026, 7, 9))
            .Add(o => o.AccessLevel, TripAccessLevel.Private));

        await _context.DisposeComponentsAsync();
        await overview.InvokeAsync(() => route.SetResult(
            ApiResult<IReadOnlyList<TrackPointDto>>.Success([TestTrips.Point(49.84, 24.03)])));

        Assert.Equal(3, _api.TripPartTokens.Count);
        Assert.All(_api.TripPartTokens, token => Assert.True(token.IsCancellationRequested));
        Assert.Empty(_maps.Maps);
    }
}
