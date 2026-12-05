using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Web.Models;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Pages;

/// <summary>The address of a share link, followed through the router and the layouts of the whole application.</summary>
public sealed class SharedTripRoutingTests : IAsyncLifetime
{
    private const string Token = "Sh4re_T0ken-value";

    private readonly BunitContext _context = new();
    private readonly FakeApiClient _api = new();
    private readonly BunitAuthorizationContext _authorization;

    public SharedTripRoutingTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddMudServices();
        _context.Services.AddSingleton<IApiClient>(_api);
        _context.Services.AddSingleton<IMapRenderer>(new FakeMapRenderer());
        _context.Services.AddSingleton<IAuthSession>(new FakeAuthSession());
        _authorization = _context.AddAuthorization();
    }

    public Task InitializeAsync() => Task.CompletedTask;

    // MudBlazor registers services that can only be disposed asynchronously.
    public async Task DisposeAsync() => await _context.DisposeAsync();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShareLink_SignedInOrNot_ShowsTheTripWithoutAskingToSignIn(bool signedIn)
    {
        if (signedIn)
        {
            _authorization.SetAuthorized("Ann");
        }

        _api.AnswerSharedTrip(ApiResult<SharedTripDto>.Success(
            TestTrips.Shared("Lviv weekend", new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 9))));

        var app = Open($"shared/{Token}");

        Assert.Equal("Lviv weekend", app.Find("h1").TextContent.Trim());
        Assert.Equal($"shared/{Token}", Address());
        Assert.Equal([Token], _api.SharedTripRequests);
        // The whole page, layout included: no menu, no account, no way to the pages that need a sign-in.
        Assert.Empty(app.FindAll("a, button, nav, form, input"));
        Assert.DoesNotContain("Log", app.Find("header").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain(Token, app.Markup, StringComparison.Ordinal);
    }

    // Shows that the redirect would be seen here if the guest page asked for a sign-in.
    [Fact]
    public void PageOfATrip_SignedOut_RedirectsToLogin()
    {
        Open($"trips/{Guid.NewGuid()}");

        Assert.Equal("login", Address());
    }

    private IRenderedComponent<App> Open(string address)
    {
        _context.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
        return _context.Render<App>();
    }

    private string Address()
    {
        var navigation = _context.Services.GetRequiredService<NavigationManager>();
        return navigation.ToBaseRelativePath(navigation.Uri);
    }
}
