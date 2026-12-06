using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TripTracker.SharedKernel.TripTracker.Markers;
using TripTracker.SharedKernel.TripTracker.Photos;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Tracking;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Web.Layout;
using TripTracker.Web.Models;
using TripTracker.Web.Pages;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Pages;

public sealed class SharedTripPageTests : IAsyncLifetime
{
    private const string Token = "Sh4re_T0ken-value";

    private const string Interactive = "a, button, form, input, select, textarea";

    private static readonly SharedTripDto Lviv = TestTrips.Shared(
        "Lviv weekend", new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 9)) with
    {
        Description = "Old town and coffee.",
    };

    private static readonly ApiError Broken = new("db.broken", "NpgsqlException: 42P01", ErrorType.INTERNAL);

    private readonly BunitContext _context = new();
    private readonly FakeApiClient _api = new();
    private readonly FakeMapRenderer _maps = new();

    public SharedTripPageTests()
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
    public void SharedTrip_Page_IsForGuestsAtTheAddressOfTheShareLink()
    {
        var page = typeof(SharedTrip);

        Assert.Equal("/shared/{Token}", page.GetCustomAttribute<RouteAttribute>()!.Template);
        Assert.NotNull(page.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Null(page.GetCustomAttribute<AuthorizeAttribute>());
        Assert.Equal(typeof(GuestLayout), page.GetCustomAttribute<LayoutAttribute>()!.LayoutType);
    }

    [Fact]
    public void SharedTrip_Loaded_ShowsTheTripTheDistanceAndTheMarkers()
    {
        _api.AnswerSharedTrip(Success(Lviv));
        _api.SummaryResult = Summary(new TrackSummaryDto(12.347, 345, null, null, 12_000));
        _api.MarkersResult = Markers(
            TestTrips.Marker("Hostel", MarkerCategory.Lodging, new DateOnly(2026, 7, 2)),
            TestTrips.Marker("Castle hill", MarkerCategory.Landmark, null));

        var page = Render(Token);

        Assert.Equal("Lviv weekend", page.Find("h1").TextContent.Trim());
        Assert.Equal(["1 Jul 2026 – 9 Jul 2026", "9 days", "12.35 km", "345", "3 h 20 min"], Facts(page));
        Assert.Equal("Old town and coffee.", page.Find(".trip-description").TextContent);
        Assert.Equal(
            ["Hostel|Lodging|2026-07-02", "Castle hill|Landmark|no visit date"],
            page.FindAll(".markers-table tbody tr")
                .Select(row => string.Join('|', row.QuerySelectorAll("td").Select(cell => cell.TextContent.Trim()))));
    }

    [Fact]
    public void SharedTrip_Loaded_GivesTheRouteAndMarkersToTheMap()
    {
        _api.AnswerSharedTrip(Success(Lviv));
        _api.RouteResult = Route(TestTrips.Point(49.84, 24.03), TestTrips.Point(49.85, 24.04));
        _api.MarkersResult = Markers(TestTrips.Marker("Hostel", MarkerCategory.Lodging, null));

        Render(Token);

        var map = Assert.Single(_maps.Maps);
        Assert.Equal([new MapPoint(49.84, 24.03), new MapPoint(49.85, 24.04)], map.Route);
        Assert.Equal("Hostel", Assert.Single(map.Markers).Title);
    }

    [Fact]
    public void SharedTrip_Loaded_AsksForEverythingAsAGuestWithTheShareToken()
    {
        _api.AnswerSharedTrip(Success(Lviv));

        Render(Token);

        Assert.Equal([Token], _api.SharedTripRequests);
        Assert.Equal([(Lviv.Id, Token), (Lviv.Id, Token), (Lviv.Id, Token)], _api.SharedPartRequests);
        Assert.Empty(_api.SingleTripRequests);
        Assert.Empty(_api.TripPartRequests);
    }

    [Theory]
    [InlineData(TripAccessLevel.ByLink)]
    [InlineData(TripAccessLevel.Public)]
    public void SharedTrip_AccessLevel_IsNotShown(TripAccessLevel level)
    {
        _api.AnswerSharedTrip(Success(Lviv with { AccessLevel = level }));

        var page = Render(Token);

        Assert.DoesNotContain("Who can see it", page.Markup, StringComparison.Ordinal);
        Assert.Equal(["1 Jul 2026 – 9 Jul 2026", "9 days"], Facts(page));
    }

    [Fact]
    public void SharedTrip_Loaded_OffersNothingToPressFillInOrFollow()
    {
        _api.AnswerSharedTrip(Success(Lviv));
        _api.RouteResult = Route(TestTrips.Point(49.84, 24.03), TestTrips.Point(49.85, 24.04));
        _api.MarkersResult = Markers(TestTrips.Marker("Hostel", MarkerCategory.Lodging, null));

        var page = Render(Token);

        Assert.Single(page.FindAll(".markers-table"));
        Assert.Empty(page.FindAll(Interactive));
    }

    [Fact]
    public void SharedTrip_Loaded_WritesNeitherTheTokenNorAnyIdOnThePage()
    {
        var marker = TestTrips.Marker("Hostel", MarkerCategory.Lodging, null);
        _api.AnswerSharedTrip(Success(Lviv));
        _api.RouteResult = Route(TestTrips.Point(49.84, 24.03), TestTrips.Point(49.85, 24.04));
        _api.MarkersResult = Markers(marker);

        var page = Render(Token);

        foreach (var secret in new[] { Token, Lviv.Id.ToString(), marker.Id.ToString(), marker.TripId.ToString() })
        {
            Assert.DoesNotContain(secret, page.Markup, StringComparison.OrdinalIgnoreCase);
        }
    }

    // The server answers a wrong token, a private trip and a hidden one with NotFound; a Forbidden must not read
    // differently either.
    [Theory]
    [InlineData("trip.not.found", ErrorType.NOT_FOUND)]
    [InlineData("client.resource.not.found", ErrorType.NOT_FOUND)]
    [InlineData("trip.access.forbidden", ErrorType.FORBIDDEN)]
    [InlineData("client.access.forbidden", ErrorType.FORBIDDEN)]
    public void SharedTrip_NotToBeSeen_ShowsTheSameTripNotFoundPage(string code, ErrorType type)
    {
        _api.AnswerSharedTrip(Failure(new ApiError(code, "Trip 42 is hidden by a moderator", type)));

        var page = Render(Token);

        Assert.Equal("Trip not found", page.Find("h1").TextContent.Trim());
        Assert.Equal(
            ["Trip not found", "This link does not lead to a trip that you can see."],
            page.FindAll("h1, p").Select(element => element.TextContent.Trim()));
        Assert.DoesNotContain("moderator", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain(code, page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain(Token, page.Markup, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("[role=alert]"));
        Assert.Empty(page.FindAll(Interactive));
        Assert.Empty(_api.SharedPartRequests);
    }

    [Theory]
    [InlineData(ErrorType.INTERNAL)]
    [InlineData(ErrorType.FAILURE)]
    [InlineData(ErrorType.VALIDATION)]
    [InlineData(ErrorType.UNAUTHORIZED)]
    [InlineData(ErrorType.TOO_MANY_REQUESTS)]
    public void SharedTrip_OtherError_ShowsOnlyAGeneralMessage(ErrorType type)
    {
        _api.AnswerSharedTrip(Failure(new ApiError("db.broken", "NpgsqlException: 42P01 at trips.trips", type)));

        var page = Render(Token);

        Assert.Equal(
            "This trip could not be loaded. Check your connection and try again.",
            page.Find("[role=alert]").TextContent.Trim());
        Assert.DoesNotContain("Npgsql", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("db.broken", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Trip not found", page.Markup, StringComparison.Ordinal);
        Assert.Empty(page.FindAll(Interactive));
    }

    [Fact]
    public void SharedTrip_EveryPartFails_StillShowsTheTrip()
    {
        _api.AnswerSharedTrip(Success(Lviv));
        _api.SummaryResult = ApiResult<TrackSummaryDto>.Failure([Broken]);
        _api.RouteResult = ApiResult<IReadOnlyList<TrackPointDto>>.Failure([Broken]);
        _api.MarkersResult = ApiResult<IReadOnlyList<MarkerDto>>.Failure([Broken]);

        var page = Render(Token);

        Assert.Equal("Lviv weekend", page.Find("h1").TextContent.Trim());
        Assert.Equal("Old town and coffee.", page.Find(".trip-description").TextContent);
        Assert.Contains("The distance and recorded time could not be loaded.", page.Markup, StringComparison.Ordinal);
        Assert.Contains("The route could not be loaded.", page.Markup, StringComparison.Ordinal);
        Assert.Contains("The markers could not be loaded.", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Npgsql", page.Markup, StringComparison.Ordinal);
        Assert.Empty(page.FindAll(Interactive));
    }

    [Fact]
    public async Task SharedTrip_Waiting_ShowsProgressThenTheTrip()
    {
        var answer = new TaskCompletionSource<ApiResult<SharedTripDto>>();
        _api.SharedTripAnswers.Enqueue(answer.Task);
        var page = Render(Token);
        Assert.Single(page.FindAll("[aria-label='Loading the trip']"));

        await Answer(page, answer, Success(Lviv));

        Assert.Equal("Lviv weekend", page.Find("h1").TextContent.Trim());
        Assert.Empty(page.FindAll("[aria-label='Loading the trip']"));
    }

    [Fact]
    public async Task SharedTrip_AnotherToken_LoadsThatTripAndIgnoresTheLateAnswer()
    {
        var late = new TaskCompletionSource<ApiResult<SharedTripDto>>();
        var odesa = Lviv with { Id = Guid.NewGuid(), Title = "Odesa" };
        _api.SharedTripAnswers.Enqueue(late.Task);
        _api.AnswerSharedTrip(Success(odesa));
        var page = Render(Token);

        page.Render(parameters => parameters.Add(p => p.Token, "other-token"));
        await Answer(page, late, Success(Lviv));

        Assert.Equal("Odesa", page.Find("h1").TextContent.Trim());
        Assert.Equal([Token, "other-token"], _api.SharedTripRequests);
        Assert.True(_api.SharedTripTokens[0].IsCancellationRequested);
        Assert.Equal(Enumerable.Repeat((odesa.Id, "other-token"), 3), _api.SharedPartRequests);
    }

    // The same trip can be reached by a new link: what was loaded with the old token is loaded again.
    [Fact]
    public void SharedTrip_AnotherTokenOfTheSameTrip_LoadsThePartsWithTheNewToken()
    {
        _api.AnswerSharedTrip(Success(Lviv));
        _api.AnswerSharedTrip(Success(Lviv));
        var page = Render(Token);

        page.Render(parameters => parameters.Add(p => p.Token, "other-token"));

        Assert.Equal(
            [Token, Token, Token, "other-token", "other-token", "other-token"],
            _api.SharedPartRequests.Select(request => request.ShareToken));
    }

    [Fact]
    public void SharedTrip_SameTokenSetAgain_DoesNotLoadAgain()
    {
        _api.AnswerSharedTrip(Success(Lviv));
        var page = Render(Token);

        page.Render(parameters => parameters.Add(p => p.Token, Token));

        Assert.Single(_api.SharedTripRequests);
    }

    [Fact]
    public async Task SharedTrip_Left_CancelsTheRequest()
    {
        _api.SharedTripAnswers.Enqueue(new TaskCompletionSource<ApiResult<SharedTripDto>>().Task);
        Render(Token);

        await _context.DisposeComponentsAsync();

        Assert.True(Assert.Single(_api.SharedTripTokens).IsCancellationRequested);
    }

    [Fact]
    public void SharedTrip_Loaded_ShowsThePhotosAsAGuestWithTheShareToken()
    {
        var photo = TestPhotos.Photo("IMG_1.jpg");
        _api.AnswerSharedTrip(Success(Lviv));
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Success([photo]);

        var page = Render(Token);

        Assert.Contains(page.FindAll("h2"), heading => heading.TextContent.Trim() == "Photos");
        Assert.Equal([(Lviv.Id, Token)], _api.SharedPhotoRequests);
        Assert.Equal([(Lviv.Id, photo.Id, Token)], _api.SharedThumbnailRequests);
        Assert.Single(page.FindAll(".photo-grid button"));

        // Not one call went out as the signed-in user.
        Assert.Empty(_api.PhotoRequests);
        Assert.Empty(_api.ThumbnailRequests);
    }

    [Fact]
    public void SharedTrip_WithPhotos_OffersNothingToEditOnlyThePhotosToChoose()
    {
        _api.AnswerSharedTrip(Success(Lviv));
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Success([TestPhotos.Photo(), TestPhotos.Photo()]);

        var page = Render(Token);

        Assert.Equal(2, page.FindAll(Interactive).Count);
        Assert.All(page.FindAll(Interactive), element =>
        {
            Assert.Equal("button", element.TagName.ToLowerInvariant());
            Assert.Equal("photo-tile", element.ClassName);
        });
    }

    [Fact]
    public void SharedTrip_WithPhotos_WritesNeitherTheTokenNorAnyIdOnThePage()
    {
        var marker = TestTrips.Marker("Hostel", MarkerCategory.Lodging, null);
        var photo = TestPhotos.Photo("IMG_1.jpg", marker.Id) with { TripId = Lviv.Id };
        _api.AnswerSharedTrip(Success(Lviv));
        _api.MarkersResult = Markers(marker);
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Success([photo]);
        _api.ThumbnailAnswer = _ => Task.FromResult(
            ApiResult<PhotoThumbnail>.Success(new PhotoThumbnail("data:image/png;base64,AAAA")));
        var page = Render(Token);

        page.Find(".photo-grid button").Click();

        foreach (var secret in new[] { Token, Lviv.Id.ToString(), photo.Id.ToString(), marker.Id.ToString() })
        {
            Assert.DoesNotContain(secret, page.Markup, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void SharedTrip_PhotoOfAMarker_ShowsTheMarkerAndAPhotoWithoutOneHasNoPlace()
    {
        var marker = TestTrips.Marker("Hostel", MarkerCategory.Lodging, null);
        _api.AnswerSharedTrip(Success(Lviv));
        _api.RouteResult = Route(TestTrips.Point(49.84, 24.03), TestTrips.Point(49.85, 24.04));
        _api.MarkersResult = Markers(marker);
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Success([
            TestPhotos.Photo("IMG_1.jpg", marker.Id),
            TestPhotos.Photo("IMG_2.jpg"),
        ]);
        var page = Render(Token);

        page.FindAll(".photo-grid button")[0].Click();
        Assert.Equal("Showing the place of IMG_1.jpg on the map", page.Find(".photo-place").TextContent);
        Assert.Equal(0, Assert.Single(Assert.Single(_maps.Maps).Places).MarkerIndex);

        page.FindAll(".photo-grid button")[1].Click();
        Assert.Equal("Location unknown for IMG_2.jpg", page.Find(".photo-place").TextContent);
        Assert.Single(_maps.Maps);
    }

    [Fact]
    public void SharedTrip_PhotosFail_OnlyThePhotosSayso()
    {
        _api.AnswerSharedTrip(Success(Lviv));
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Failure([Broken]);
        _api.MarkersResult = Markers(TestTrips.Marker("Hostel", MarkerCategory.Lodging, null));

        var page = Render(Token);

        Assert.Equal("Lviv weekend", page.Find("h1").TextContent.Trim());
        Assert.Single(page.FindAll(".markers-table tbody tr"));
        Assert.Contains("The photos could not be loaded.", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Npgsql", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("db.broken", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void SharedTrip_NotFound_AsksForNoPhotos()
    {
        _api.AnswerSharedTrip(Failure(new ApiError("trip.not.found", "Trip 42 is hidden", ErrorType.NOT_FOUND)));

        var page = Render(Token);

        Assert.DoesNotContain("Photos", page.Markup, StringComparison.Ordinal);
        Assert.Empty(_api.SharedPhotoRequests);
        Assert.Empty(_api.SharedThumbnailRequests);
    }

    private IRenderedComponent<SharedTrip> Render(string token) =>
        _context.Render<SharedTrip>(parameters => parameters.Add(p => p.Token, token));

    // Completed on the renderer's dispatcher, the page goes on before this returns: nothing to wait for with a timeout.
    private static Task Answer<T>(IRenderedComponent<SharedTrip> page, TaskCompletionSource<T> pending, T answer) =>
        page.InvokeAsync(() => pending.SetResult(answer));

    private static string[] Facts(IRenderedComponent<SharedTrip> page) =>
        page.FindAll(".trip-facts dd").Select(value => value.TextContent.Trim()).ToArray();

    private static ApiResult<SharedTripDto> Success(SharedTripDto trip) => ApiResult<SharedTripDto>.Success(trip);

    private static ApiResult<SharedTripDto> Failure(ApiError error) => ApiResult<SharedTripDto>.Failure([error]);

    private static ApiResult<TrackSummaryDto> Summary(TrackSummaryDto summary) =>
        ApiResult<TrackSummaryDto>.Success(summary);

    private static ApiResult<IReadOnlyList<TrackPointDto>> Route(params TrackPointDto[] points) =>
        ApiResult<IReadOnlyList<TrackPointDto>>.Success(points);

    private static ApiResult<IReadOnlyList<MarkerDto>> Markers(params MarkerDto[] markers) =>
        ApiResult<IReadOnlyList<MarkerDto>>.Success(markers);
}
