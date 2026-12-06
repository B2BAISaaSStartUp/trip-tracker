using System.Net;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TripTracker.SharedKernel.TripTracker.Markers;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Tracking;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Web.Pages;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Pages;

/// <summary>
/// What goes over the network when a page shows photos: the real client and the real token handler run, and only the
/// server is a stand-in. A user is signed in in this browser the whole time.
/// </summary>
public sealed class PhotoRequestsOnThePageTests : IAsyncLifetime
{
    private const string ShareToken = "Sh4re_T0ken-value";
    private const string UserToken = "user-access-token";

    // Rendering MudBlazor for the first time is slow; the default of one second is too short on a cold run.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];

    private readonly BunitContext _context = new();
    private readonly FakeAuthSession _session = new() { AccessToken = UserToken };
    private readonly FakeMapRenderer _maps = new();

    public PhotoRequestsOnThePageTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddMudServices();
        _context.Services.AddSingleton<IMapRenderer>(_maps);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    // MudBlazor registers services that can only be disposed asynchronously.
    public async Task DisposeAsync() => await _context.DisposeAsync();

    [Fact]
    public void SharedTrip_PhotosShown_NeitherTheListNorTheThumbnailsAreAskedForWithTheUserToken()
    {
        var trip = TestTrips.Shared("Lviv weekend", new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 9));
        var server = Server(trip.Id, ServerResponses.Ok(trip), photoCount: 3);
        UseServer(server);

        var page = _context.Render<SharedTrip>(parameters => parameters.Add(p => p.Token, ShareToken));
        page.WaitForAssertion(() => Assert.Equal(3, page.FindAll(".photo-grid img").Count), Patience);

        var photoRequests = server.Requests.Where(request => request.Uri.AbsolutePath.Contains("/photos")).ToList();
        Assert.Equal(4, photoRequests.Count);
        Assert.Single(photoRequests, request => request.Uri.AbsolutePath.EndsWith("/photos", StringComparison.Ordinal));
        Assert.Equal(3, photoRequests.Count(request => request.Uri.AbsolutePath.EndsWith("/thumbnail", StringComparison.Ordinal)));
        Assert.All(photoRequests, request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Null(request.Authorization);
            Assert.Equal($"?shareToken={ShareToken}", request.Uri.Query);
            Assert.DoesNotContain(UserToken, request.Uri.AbsoluteUri, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void SharedTrip_PhotosShown_NoRequestOfThePageCarriesTheUserTokenOrEndsTheSession()
    {
        var trip = TestTrips.Shared("Lviv weekend", new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 9));
        var server = Server(trip.Id, ServerResponses.Ok(trip), photoCount: 2);
        UseServer(server);

        var page = _context.Render<SharedTrip>(parameters => parameters.Add(p => p.Token, ShareToken));
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".photo-grid img").Count), Patience);

        Assert.NotEmpty(server.Requests);
        Assert.All(server.Requests, request => Assert.Null(request.Authorization));
        Assert.Equal(0, _session.SignOuts);
        Assert.DoesNotContain(ShareToken, page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void SharedTrip_ServerRefusesTheLink_PhotosAreNotAskedForAndTheSessionStays()
    {
        var server = new RecordingHttpHandler(_ => RecordingHttpHandler.Json(
            ServerResponses.Failed(Error.NotFound("trip.not.found", "x")),
            HttpStatusCode.NotFound));
        UseServer(server);

        var page = _context.Render<SharedTrip>(parameters => parameters.Add(p => p.Token, ShareToken));

        page.WaitForAssertion(() => Assert.Equal("Trip not found", page.Find("h1").TextContent.Trim()), Patience);
        Assert.DoesNotContain(server.Requests, request => request.Uri.AbsolutePath.Contains("/photos"));
        Assert.Equal(0, _session.SignOuts);
    }

    [Fact]
    public void TripDetails_PhotosShown_AreAskedForWithTheUserTokenAndNoShareToken()
    {
        // The same check on the page of the signed-in user: it shows the check can tell the two apart.
        var trip = TestTrips.Trip("Lviv weekend", new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 9));
        var server = Server(trip.Id, ServerResponses.Ok(trip), photoCount: 2);
        UseServer(server);

        var page = _context.Render<TripDetails>(parameters => parameters.Add(p => p.Id, trip.Id));
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".photo-grid img").Count), Patience);

        var photoRequests = server.Requests.Where(request => request.Uri.AbsolutePath.Contains("/photos")).ToList();
        Assert.Equal(3, photoRequests.Count);
        Assert.All(photoRequests, request =>
        {
            Assert.Equal($"Bearer {UserToken}", request.Authorization);
            Assert.Equal(string.Empty, request.Uri.Query);
            Assert.DoesNotContain(UserToken, request.Uri.AbsoluteUri, StringComparison.Ordinal);
        });
    }

    private void UseServer(RecordingHttpHandler server)
    {
        var http = new HttpClient(new BearerTokenHandler(_session) { InnerHandler = server })
        {
            BaseAddress = new Uri("http://api.test/"),
        };
        _context.Services.AddSingleton<IApiClient>(new ApiClient(http));
    }

    /// <summary>A server that knows one trip with a route, a marker and some photos, as a guest sees them.</summary>
    private static RecordingHttpHandler Server(Guid tripId, string tripBody, int photoCount)
    {
        var photos = Enumerable.Range(1, photoCount).Select(number => TestPhotos.Photo($"IMG_{number}.jpg") with { TripId = tripId }).ToArray();
        return new RecordingHttpHandler(uri =>
        {
            var path = uri.AbsolutePath;
            if (path.EndsWith("/thumbnail", StringComparison.Ordinal))
            {
                return RecordingHttpHandler.Image(Jpeg);
            }

            if (path.EndsWith("/photos", StringComparison.Ordinal))
            {
                return RecordingHttpHandler.Json(ServerResponses.Ok(photos));
            }

            if (path.EndsWith("/track/summary", StringComparison.Ordinal))
            {
                return RecordingHttpHandler.Json(ServerResponses.Ok(new TrackSummaryDto(0, 0, null, null, 0)));
            }

            if (path.EndsWith("/track", StringComparison.Ordinal))
            {
                return RecordingHttpHandler.Json(ServerResponses.Ok(Array.Empty<TrackPointDto>()));
            }

            if (path.EndsWith("/markers", StringComparison.Ordinal))
            {
                return RecordingHttpHandler.Json(ServerResponses.Ok(Array.Empty<MarkerDto>()));
            }

            return path.EndsWith($"/{tripId}", StringComparison.Ordinal) || path.Contains("/shared/", StringComparison.Ordinal)
                ? RecordingHttpHandler.Json(tripBody)
                : RecordingHttpHandler.Json(string.Empty, HttpStatusCode.NotFound);
        });
    }
}
