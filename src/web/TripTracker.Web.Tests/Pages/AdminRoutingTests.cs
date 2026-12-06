using System.Reflection;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TripTracker.SharedKernel.TripTracker.Administration;
using TripTracker.SharedKernel.TripTracker.Framework;
using TripTracker.Web.Models;
using TripTracker.Web.Pages;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Pages;

/// <summary>
/// The address of the administrator's section, followed through the router and the layouts of the whole
/// application. This only shows what the browser does: the API checks the role on every call.
/// </summary>
public sealed class AdminRoutingTests : IAsyncLifetime
{
    private readonly BunitContext _context = new();
    private readonly FakeApiClient _api = new();
    private readonly BunitAuthorizationContext _authorization;

    public AdminRoutingTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddMudServices();
        _context.Services.AddSingleton<IApiClient>(_api);
        _context.Services.AddSingleton<IAuthSession>(new FakeAuthSession());
        _authorization = _context.AddAuthorization();
    }

    public Task InitializeAsync() => Task.CompletedTask;

    // MudBlazor registers services that can only be disposed asynchronously.
    public async Task DisposeAsync() => await _context.DisposeAsync();

    [Fact]
    public void AdminPage_Guest_RedirectsToLogin()
    {
        Open("admin");

        Assert.Equal("login", Address());
    }

    [Fact]
    public void AdminPage_OrdinaryUser_ShowsAccessDeniedAndNoAdminContent()
    {
        _authorization.SetAuthorized("Ann");
        _authorization.SetRoles("User");

        var app = Open("admin");

        Assert.Equal("Access denied", app.Find("h1").TextContent.Trim());
        Assert.Equal("admin", Address());
        Assert.Equal(0, _api.StatisticsCalls);
        Assert.DoesNotContain("Administration", app.Find("main").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain(app.FindAll("nav a"), a => a.TextContent.Trim() == "Admin");
    }

    [Fact]
    public void AdminPage_SignedInWithoutRole_ShowsAccessDenied()
    {
        _authorization.SetAuthorized("Ann");

        var app = Open("admin");

        Assert.Equal("Access denied", app.Find("h1").TextContent.Trim());
    }

    [Fact]
    public void AdminPage_Administrator_ShowsThePageAndTheMenuEntry()
    {
        _authorization.SetAuthorized("Root");
        _authorization.SetRoles("Admin");
        _api.AnswerStatistics(ApiResult<SystemStatisticsDto>.Success(new SystemStatisticsDto(1, 2, 3)));

        var app = Open("admin");

        Assert.Equal("Administration", app.Find("h1").TextContent.Trim());
        Assert.Equal("admin", Address());
        Assert.Contains(app.FindAll("nav a"), a => a.TextContent.Trim() == "Admin");
    }

    [Fact]
    public void UsersPage_Guest_RedirectsToLogin()
    {
        Open("admin/users");

        Assert.Equal("login", Address());
    }

    [Fact]
    public void UsersPage_OrdinaryUser_ShowsAccessDeniedAndAsksTheApiForNothing()
    {
        _authorization.SetAuthorized("Ann");
        _authorization.SetRoles("User");

        var app = Open("admin/users");

        Assert.Equal("Access denied", app.Find("h1").TextContent.Trim());
        Assert.Empty(_api.AdminUserQueries);
    }

    [Fact]
    public void TripsPage_Guest_RedirectsToLogin()
    {
        Open("admin/trips");

        Assert.Equal("login", Address());
    }

    [Fact]
    public void TripsPage_OrdinaryUser_ShowsAccessDeniedAndAsksTheApiForNothing()
    {
        _authorization.SetAuthorized("Ann");
        _authorization.SetRoles("User");

        var app = Open("admin/trips");

        Assert.Equal("Access denied", app.Find("h1").TextContent.Trim());
        Assert.Empty(_api.AdminTripQueries);
    }

    [Theory]
    [InlineData(typeof(Admin))]
    [InlineData(typeof(AdminUsers))]
    [InlineData(typeof(AdminTrips))]
    public void AdminPages_RequireTheAdministratorRole(Type page)
    {
        var attribute = page.GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal(RoleNames.ADMIN, attribute.Roles);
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
