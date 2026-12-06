using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TripTracker.SharedKernel.TripTracker.Markers;
using TripTracker.SharedKernel.TripTracker.Photos;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Tracking;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Web.Models;
using TripTracker.Web.Pages;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Pages;

public sealed class TripDetailsPageTests : IAsyncLifetime
{
    private static readonly TripDto Lviv =
        TestTrips.Trip("Lviv weekend", new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 9)) with
        {
            Description = "Old town and coffee.",
        };

    private readonly BunitContext _context = new();
    private readonly FakeApiClient _api = new();
    private readonly FakeMapRenderer _maps = new();

    public TripDetailsPageTests()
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
    public void TripDetails_Page_IsForSignedInUsersAtTheTripAddress()
    {
        Assert.NotNull(typeof(TripDetails).GetCustomAttribute<AuthorizeAttribute>());
        Assert.Equal("/trips/{Id:guid}", typeof(TripDetails).GetCustomAttribute<RouteAttribute>()!.Template);
    }

    [Fact]
    public void TripDetails_Loaded_ShowsTitleDatesDurationAccessAndDescription()
    {
        _api.AnswerTrip(Success(Lviv));

        var page = Render(Lviv.Id);

        Assert.Equal("Lviv weekend", page.Find("h1").TextContent.Trim());
        Assert.Equal(["1 Jul 2026 – 9 Jul 2026", "9 days", "By link"], Facts(page));
        Assert.Equal("Old town and coffee.", page.Find(".trip-description").TextContent);
        Assert.Equal("trips", page.Find("a").GetAttribute("href"));
        Assert.Equal([Lviv.Id], _api.SingleTripRequests);
    }

    [Fact]
    public void TripDetails_OneDayWithoutDescription_SaysSo()
    {
        var day = new DateOnly(2026, 3, 14);
        _api.AnswerTrip(Success(TestTrips.Trip("Day out", day, day)));

        var page = Render(Guid.NewGuid());

        Assert.Equal("1 day", Facts(page)[1]);
        Assert.Contains("No description.", page.Markup, StringComparison.Ordinal);
        Assert.Empty(page.FindAll(".trip-description"));
    }

    [Theory]
    [InlineData(TripAccessLevel.Private, "Private")]
    [InlineData(TripAccessLevel.ByLink, "By link")]
    [InlineData(TripAccessLevel.Public, "Public")]
    public void TripDetails_AccessLevel_IsNamed(TripAccessLevel level, string name)
    {
        _api.AnswerTrip(Success(Lviv with { AccessLevel = level }));

        var page = Render(Lviv.Id);

        Assert.Equal(name, Facts(page)[2]);
    }

    [Theory]
    [InlineData("trip.not.found")]
    [InlineData("client.resource.not.found")]
    public void TripDetails_NotFound_SaysSoWithoutAskingForMore(string code)
    {
        _api.AnswerTrip(Failure(new ApiError(code, "Row 7 of trips.trips is missing", ErrorType.NOT_FOUND)));

        var page = Render(Guid.NewGuid());

        Assert.Equal("Trip not found", page.Find("h1").TextContent.Trim());
        Assert.DoesNotContain("Row 7", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain(code, page.Markup, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("button"));
        Assert.Empty(_api.TripPartRequests);
    }

    [Theory]
    [InlineData(ErrorType.INTERNAL)]
    [InlineData(ErrorType.FAILURE)]
    [InlineData(ErrorType.FORBIDDEN)]
    public void TripDetails_OtherError_ShowsOnlyAGeneralMessage(ErrorType type)
    {
        _api.AnswerTrip(Failure(new ApiError("db.broken", "NpgsqlException: 42P01 at trips.trips", type)));

        var page = Render(Guid.NewGuid());

        var alert = page.Find("[role=alert]").TextContent.Trim();
        Assert.Equal("This trip could not be loaded. Check your connection and try again.", alert);
        Assert.DoesNotContain("Npgsql", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("db.broken", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("Trip not found", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TripDetails_TryAgain_LoadsTheTrip()
    {
        _api.AnswerTrip(Failure(new ApiError("client.network.unreachable", "Unreachable.", ErrorType.FAILURE)));
        _api.AnswerTrip(Success(Lviv));
        var page = Render(Lviv.Id);

        await page.FindAll("button").Single(b => b.TextContent.Trim() == "Try again").ClickAsync(new MouseEventArgs());

        Assert.Equal("Lviv weekend", page.Find("h1").TextContent.Trim());
        Assert.Empty(page.FindAll("[role=alert]"));
    }

    [Fact]
    public async Task TripDetails_Waiting_ShowsProgressThenTheTrip()
    {
        var answer = new TaskCompletionSource<ApiResult<TripDto>>();
        _api.SingleTripAnswers.Enqueue(answer.Task);
        var page = Render(Lviv.Id);
        Assert.Single(page.FindAll("[aria-label='Loading the trip']"));

        await Answer(page, answer, Success(Lviv));

        Assert.Equal("Lviv weekend", page.Find("h1").TextContent.Trim());
        Assert.Empty(page.FindAll("[aria-label='Loading the trip']"));
    }

    [Fact]
    public async Task TripDetails_AnotherId_LoadsThatTripAndIgnoresTheLateAnswer()
    {
        var late = new TaskCompletionSource<ApiResult<TripDto>>();
        var odesa = Lviv with { Id = Guid.NewGuid(), Title = "Odesa" };
        _api.SingleTripAnswers.Enqueue(late.Task);
        _api.AnswerTrip(Success(odesa));
        var page = Render(Lviv.Id);

        page.Render(parameters => parameters.Add(p => p.Id, odesa.Id));
        await Answer(page, late, Success(Lviv));

        Assert.Equal("Odesa", page.Find("h1").TextContent.Trim());
        Assert.Equal([Lviv.Id, odesa.Id], _api.SingleTripRequests);
        Assert.True(_api.SingleTripTokens[0].IsCancellationRequested);
    }

    [Fact]
    public void TripDetails_SameIdSetAgain_DoesNotLoadAgain()
    {
        _api.AnswerTrip(Success(Lviv));
        var page = Render(Lviv.Id);

        page.Render(parameters => parameters.Add(p => p.Id, Lviv.Id));

        Assert.Single(_api.SingleTripRequests);
    }

    [Fact]
    public async Task TripDetails_Left_CancelsTheRequest()
    {
        _api.SingleTripAnswers.Enqueue(new TaskCompletionSource<ApiResult<TripDto>>().Task);
        Render(Lviv.Id);

        await _context.DisposeComponentsAsync();

        Assert.True(Assert.Single(_api.SingleTripTokens).IsCancellationRequested);
    }

    [Fact]
    public void TripDetails_RecordedRoute_ShowsBothDurationsAndTheDistanceWithLabels()
    {
        _api.AnswerTrip(Success(Lviv));
        _api.SummaryResult = Summary(new TrackSummaryDto(12.347, 345, Morning, Morning.AddHours(5), 12_000));
        _api.RouteResult = Route(TestTrips.Point(49.84, 24.03), TestTrips.Point(49.85, 24.04));

        var page = Render(Lviv.Id);

        Assert.Equal("9 days", Fact(page, "Planned duration"));
        Assert.Equal("3 h 20 min", Fact(page, "Recorded time on the move"));
        Assert.Equal("12.35 km", Fact(page, "Distance"));
        Assert.Equal("345", Fact(page, "Route points"));
        Assert.DoesNotContain("No route recorded", page.Markup, StringComparison.Ordinal);
        Assert.Equal([Lviv.Id, Lviv.Id, Lviv.Id], _api.TripPartRequests);
    }

    [Fact]
    public void TripDetails_RouteAndMarkers_AreGivenToTheMap()
    {
        _api.AnswerTrip(Success(Lviv));
        _api.RouteResult = Route(TestTrips.Point(49.84, 24.03), TestTrips.Point(49.85, 24.04));
        _api.MarkersResult = Markers(
            TestTrips.Marker("Hostel", MarkerCategory.Lodging, new DateOnly(2026, 7, 2)),
            TestTrips.Marker("Castle hill", MarkerCategory.Landmark, null));

        Render(Lviv.Id);

        var map = Assert.Single(_maps.Maps);
        Assert.Equal([new MapPoint(49.84, 24.03), new MapPoint(49.85, 24.04)], map.Route);
        Assert.Equal(
            [
                new MapMarker(49.8425, 24.0322, "Hostel", "Lodging · 2026-07-02"),
                new MapMarker(49.8425, 24.0322, "Castle hill", "Landmark · no visit date"),
            ],
            map.Markers);
    }

    [Fact]
    public void TripDetails_Markers_AreListedUnderTheMapWithCategoryAndVisitDate()
    {
        _api.AnswerTrip(Success(Lviv));
        _api.MarkersResult = Markers(
            TestTrips.Marker("Hostel", MarkerCategory.Lodging, new DateOnly(2026, 7, 2)),
            TestTrips.Marker("Coffee house", MarkerCategory.Food, new DateOnly(2026, 7, 3)),
            TestTrips.Marker("Castle hill", MarkerCategory.Landmark, null),
            TestTrips.Marker("Park", MarkerCategory.Nature, null),
            TestTrips.Marker("Meeting point", MarkerCategory.Other, null));

        var page = Render(Lviv.Id);

        Assert.Equal(
            [
                "Hostel|Lodging|2026-07-02",
                "Coffee house|Food|2026-07-03",
                "Castle hill|Landmark|no visit date",
                "Park|Nature|no visit date",
                "Meeting point|Other|no visit date",
            ],
            MarkerRows(page));
        Assert.True(
            page.Markup.IndexOf("trip-map", StringComparison.Ordinal)
                < page.Markup.IndexOf("markers-table", StringComparison.Ordinal));
        Assert.DoesNotContain("No markers yet", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void TripDetails_NoMarkers_SaysSo()
    {
        _api.AnswerTrip(Success(Lviv));
        _api.RouteResult = Route(TestTrips.Point(49.84, 24.03), TestTrips.Point(49.85, 24.04));

        var page = Render(Lviv.Id);

        Assert.Contains("No markers yet", page.Markup, StringComparison.Ordinal);
        Assert.Empty(page.FindAll(".markers-table"));
    }

    [Fact]
    public void TripDetails_UserTextWithTags_IsShownAsText()
    {
        _api.AnswerTrip(Success(Lviv with { Title = "<b>bold</b>", Description = "<i>slanted</i>" }));
        _api.MarkersResult = Markers(TestTrips.Marker("<u>under</u>", MarkerCategory.Other, null));

        var page = Render(Lviv.Id);

        Assert.Empty(page.FindAll("b, i, u"));
        Assert.Equal("<b>bold</b>", page.Find("h1").TextContent.Trim());
        Assert.Equal("<u>under</u>|Other|no visit date", Assert.Single(MarkerRows(page)));
    }

    [Fact]
    public void TripDetails_NothingRecorded_SaysSoAndDrawsNoMap()
    {
        _api.AnswerTrip(Success(Lviv));

        var page = Render(Lviv.Id);

        Assert.Contains("No route recorded", page.Markup, StringComparison.Ordinal);
        Assert.Equal(["1 Jul 2026 – 9 Jul 2026", "9 days", "By link"], Facts(page));
        Assert.Empty(_maps.Maps);
        Assert.Empty(page.FindAll("[aria-label='Loading the map']"));
    }

    [Fact]
    public void TripDetails_MarkersWithoutRoute_AreStillOnAMap()
    {
        _api.AnswerTrip(Success(Lviv));
        _api.MarkersResult = Markers(TestTrips.Marker("Hostel", MarkerCategory.Lodging, null));

        var page = Render(Lviv.Id);

        Assert.Contains("No route recorded", page.Markup, StringComparison.Ordinal);
        var map = Assert.Single(_maps.Maps);
        Assert.Empty(map.Route);
        Assert.Single(map.Markers);
    }

    [Fact]
    public void TripDetails_PointsWithoutRecordedTime_ShowsNoRecordedDuration()
    {
        _api.AnswerTrip(Success(Lviv));
        _api.SummaryResult = Summary(new TrackSummaryDto(0, 1, null, null, 0));
        _api.RouteResult = Route(TestTrips.Point(49.84, 24.03));

        var page = Render(Lviv.Id);

        Assert.Equal("0.00 km", Fact(page, "Distance"));
        Assert.DoesNotContain("Recorded time", page.Markup, StringComparison.Ordinal);
        Assert.Single(_maps.Maps);
    }

    [Fact]
    public void TripDetails_SummaryFails_StillShowsTheTripAndTheRoute()
    {
        _api.AnswerTrip(Success(Lviv));
        _api.SummaryResult = ApiResult<TrackSummaryDto>.Failure([Broken]);
        _api.RouteResult = Route(TestTrips.Point(49.84, 24.03), TestTrips.Point(49.85, 24.04));

        var page = Render(Lviv.Id);

        Assert.Contains("The distance and recorded time could not be loaded.", page.Markup, StringComparison.Ordinal);
        Assert.Equal("9 days", Fact(page, "Planned duration"));
        Assert.Equal(2, Assert.Single(_maps.Maps).Route.Count);
        AssertNoTechnicalText(page);
    }

    [Fact]
    public void TripDetails_RouteFails_StillShowsTheDistanceAndTheMarkers()
    {
        _api.AnswerTrip(Success(Lviv));
        _api.SummaryResult = Summary(new TrackSummaryDto(3.5, 40, Morning, Morning.AddHours(1), 1800));
        _api.RouteResult = ApiResult<IReadOnlyList<TrackPointDto>>.Failure([Broken]);
        _api.MarkersResult = Markers(TestTrips.Marker("Hostel", MarkerCategory.Lodging, null));

        var page = Render(Lviv.Id);

        Assert.Contains("The route could not be loaded.", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("No route recorded", page.Markup, StringComparison.Ordinal);
        Assert.Equal("3.50 km", Fact(page, "Distance"));
        Assert.Single(Assert.Single(_maps.Maps).Markers);
        AssertNoTechnicalText(page);
    }

    [Fact]
    public void TripDetails_MarkersFail_StillShowsTheRoute()
    {
        _api.AnswerTrip(Success(Lviv));
        _api.RouteResult = Route(TestTrips.Point(49.84, 24.03), TestTrips.Point(49.85, 24.04));
        _api.MarkersResult = ApiResult<IReadOnlyList<MarkerDto>>.Failure([Broken]);

        var page = Render(Lviv.Id);

        Assert.Contains("The markers could not be loaded.", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("No markers yet", page.Markup, StringComparison.Ordinal);
        Assert.Empty(page.FindAll(".markers-table"));
        Assert.Equal(2, Assert.Single(_maps.Maps).Route.Count);
        AssertNoTechnicalText(page);
    }

    [Fact]
    public void TripDetails_EveryPartFails_StillShowsTheTrip()
    {
        _api.AnswerTrip(Success(Lviv));
        _api.SummaryResult = ApiResult<TrackSummaryDto>.Failure([Broken]);
        _api.RouteResult = ApiResult<IReadOnlyList<TrackPointDto>>.Failure([Broken]);
        _api.MarkersResult = ApiResult<IReadOnlyList<MarkerDto>>.Failure([Broken]);

        var page = Render(Lviv.Id);

        Assert.Equal("Lviv weekend", page.Find("h1").TextContent.Trim());
        Assert.Equal("Old town and coffee.", page.Find(".trip-description").TextContent);
        Assert.Contains("The route could not be loaded.", page.Markup, StringComparison.Ordinal);
        Assert.Contains("The markers could not be loaded.", page.Markup, StringComparison.Ordinal);
        Assert.Empty(_maps.Maps);
        AssertNoTechnicalText(page);
    }

    [Fact]
    public async Task TripDetails_SlowRoute_DoesNotHoldBackTheTripOrTheDistance()
    {
        var route = new TaskCompletionSource<ApiResult<IReadOnlyList<TrackPointDto>>>();
        _api.AnswerTrip(Success(Lviv));
        _api.SummaryResult = Summary(new TrackSummaryDto(3.5, 40, Morning, Morning.AddHours(1), 1800));
        _api.RouteAnswer = route.Task;
        _api.MarkersResult = Markers(TestTrips.Marker("Hostel", MarkerCategory.Lodging, null));

        var page = Render(Lviv.Id);

        Assert.Equal("Lviv weekend", page.Find("h1").TextContent.Trim());
        Assert.Equal("3.50 km", Fact(page, "Distance"));
        Assert.Single(MarkerRows(page));
        Assert.Single(page.FindAll("[aria-label='Loading the map']"));
        Assert.Empty(_maps.Maps);

        await Answer(page, route, Route(TestTrips.Point(49.84, 24.03), TestTrips.Point(49.85, 24.04)));

        Assert.Single(_maps.Maps);
        Assert.Empty(page.FindAll("[aria-label='Loading the map']"));
    }

    [Fact]
    public async Task TripDetails_Left_DisposesTheMap()
    {
        _api.AnswerTrip(Success(Lviv));
        _api.RouteResult = Route(TestTrips.Point(49.84, 24.03), TestTrips.Point(49.85, 24.04));
        Render(Lviv.Id);

        await _context.DisposeComponentsAsync();

        Assert.Equal(1, Assert.Single(_maps.Maps).Disposals);
    }

    [Fact]
    public void TripDetails_AnotherTrip_ReplacesTheMap()
    {
        var odesa = Lviv with { Id = Guid.NewGuid(), Title = "Odesa" };
        _api.AnswerTrip(Success(Lviv));
        _api.AnswerTrip(Success(odesa));
        _api.RouteResult = Route(TestTrips.Point(49.84, 24.03), TestTrips.Point(49.85, 24.04));
        var page = Render(Lviv.Id);

        page.Render(parameters => parameters.Add(p => p.Id, odesa.Id));

        Assert.Equal(2, _maps.Maps.Count);
        Assert.Equal([1, 0], _maps.Maps.Select(m => m.Disposals));
    }

    [Fact]
    public void TripDetails_Loaded_ShowsThePhotosOfTheTripUnderTheirOwnHeading()
    {
        var photo = TestPhotos.Photo("IMG_1.jpg");
        _api.AnswerTrip(Success(Lviv));
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Success([photo]);

        var page = Render(Lviv.Id);

        Assert.Contains(page.FindAll("h2"), heading => heading.TextContent.Trim() == "Photos");
        Assert.Equal([Lviv.Id], _api.PhotoRequests);
        Assert.Equal([(Lviv.Id, photo.Id)], _api.ThumbnailRequests);
        Assert.Single(page.FindAll(".photo-grid button"));
    }

    [Fact]
    public void TripDetails_NoPhotos_SaysSoNextToTheRestOfTheTrip()
    {
        _api.AnswerTrip(Success(Lviv));

        var page = Render(Lviv.Id);

        Assert.Contains("No photos yet", page.Markup, StringComparison.Ordinal);
        Assert.Contains("No markers yet", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void TripDetails_PhotosFail_OnlyThePhotosSayso()
    {
        _api.AnswerTrip(Success(Lviv));
        _api.PhotosResult = ApiResult<IReadOnlyList<PhotoDto>>.Failure([Broken]);
        _api.MarkersResult = Markers(TestTrips.Marker("Hostel", MarkerCategory.Lodging, null));
        _api.RouteResult = Route(TestTrips.Point(49.84, 24.03), TestTrips.Point(49.85, 24.04));

        var page = Render(Lviv.Id);

        Assert.Equal("Lviv weekend", page.Find("h1").TextContent.Trim());
        Assert.Single(MarkerRows(page));
        Assert.Single(_maps.Maps);
        Assert.Contains("The photos could not be loaded.", page.Markup, StringComparison.Ordinal);
        AssertNoTechnicalText(page);
    }

    [Fact]
    public async Task TripDetails_SlowPhotos_DoNotHoldBackTheRest()
    {
        var photos = new TaskCompletionSource<ApiResult<IReadOnlyList<PhotoDto>>>();
        _api.AnswerTrip(Success(Lviv));
        _api.PhotosAnswer = photos.Task;
        _api.MarkersResult = Markers(TestTrips.Marker("Hostel", MarkerCategory.Lodging, null));

        var page = Render(Lviv.Id);

        Assert.Single(MarkerRows(page));
        Assert.Single(page.FindAll("[aria-label='Loading the photos']"));

        await Answer(page, photos, ApiResult<IReadOnlyList<PhotoDto>>.Success([TestPhotos.Photo()]));

        Assert.Single(page.FindAll(".photo-grid button"));
        Assert.Empty(page.FindAll("[aria-label='Loading the photos']"));
    }

    [Fact]
    public void TripDetails_AnotherTrip_ShowsThePhotosOfThatTrip()
    {
        var odesa = Lviv with { Id = Guid.NewGuid(), Title = "Odesa" };
        _api.AnswerTrip(Success(Lviv));
        _api.AnswerTrip(Success(odesa));
        var page = Render(Lviv.Id);

        page.Render(parameters => parameters.Add(p => p.Id, odesa.Id));

        Assert.Equal([Lviv.Id, odesa.Id], _api.PhotoRequests);
    }

    private static readonly DateTimeOffset Morning = new(2026, 7, 1, 9, 0, 0, TimeSpan.Zero);

    private static readonly ApiError Broken = new("db.broken", "NpgsqlException: 42P01", ErrorType.INTERNAL);

    private static void AssertNoTechnicalText(IRenderedComponent<TripDetails> page)
    {
        Assert.DoesNotContain("Npgsql", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("db.broken", page.Markup, StringComparison.Ordinal);
    }

    private static string[] MarkerRows(IRenderedComponent<TripDetails> page) =>
        page.FindAll(".markers-table tbody tr")
            .Select(row => string.Join('|', row.QuerySelectorAll("td").Select(cell => cell.TextContent.Trim())))
            .ToArray();

    private static string Fact(IRenderedComponent<TripDetails> page, string label) =>
        page.FindAll(".trip-facts > div")
            .Single(fact => fact.QuerySelector("dt")!.TextContent.Trim() == label)
            .QuerySelector("dd")!.TextContent.Trim();

    private static ApiResult<TrackSummaryDto> Summary(TrackSummaryDto summary) =>
        ApiResult<TrackSummaryDto>.Success(summary);

    private static ApiResult<IReadOnlyList<TrackPointDto>> Route(params TrackPointDto[] points) =>
        ApiResult<IReadOnlyList<TrackPointDto>>.Success(points);

    private static ApiResult<IReadOnlyList<MarkerDto>> Markers(params MarkerDto[] markers) =>
        ApiResult<IReadOnlyList<MarkerDto>>.Success(markers);

    // Completed on the renderer's dispatcher, the page goes on before this returns: nothing to wait for with a timeout.
    private static Task Answer<T>(IRenderedComponent<TripDetails> page, TaskCompletionSource<T> pending, T answer) =>
        page.InvokeAsync(() => pending.SetResult(answer));

    private IRenderedComponent<TripDetails> Render(Guid id) =>
        _context.Render<TripDetails>(parameters => parameters.Add(p => p.Id, id));

    private static string[] Facts(IRenderedComponent<TripDetails> page) =>
        page.FindAll(".trip-facts dd").Select(value => value.TextContent.Trim()).ToArray();

    private static ApiResult<TripDto> Success(TripDto trip) => ApiResult<TripDto>.Success(trip);

    private static ApiResult<TripDto> Failure(ApiError error) => ApiResult<TripDto>.Failure([error]);
}
