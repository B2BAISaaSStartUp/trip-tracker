using Bunit;
using Bunit.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TripTracker.Web.Layout;

namespace TripTracker.Web.Tests.Layout;

public sealed class NavMenuTests : IAsyncLifetime
{
    private readonly BunitContext _context = new();
    private readonly BunitAuthorizationContext _authorization;

    public NavMenuTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddMudServices();
        _authorization = _context.AddAuthorization();
    }

    public Task InitializeAsync() => Task.CompletedTask;

    // MudBlazor registers services that can only be disposed asynchronously.
    public async Task DisposeAsync() => await _context.DisposeAsync();

    [Fact]
    public void Menu_Administrator_ShowsTheAdminEntry()
    {
        _authorization.SetAuthorized("Root");
        _authorization.SetRoles("Admin");

        var menu = _context.Render<NavMenu>();

        var link = menu.FindAll("a").Single(a => a.TextContent.Trim() == "Admin");
        Assert.Equal("admin", link.GetAttribute("href"));
    }

    [Fact]
    public void Menu_OrdinaryUser_HidesTheAdminEntry()
    {
        _authorization.SetAuthorized("Ann");
        _authorization.SetRoles("User");

        var menu = _context.Render<NavMenu>();

        Assert.DoesNotContain(menu.FindAll("a"), a => a.TextContent.Trim() == "Admin");
        Assert.Contains(menu.FindAll("a"), a => a.TextContent.Trim() == "My trips");
    }

    [Fact]
    public void Menu_SignedInWithoutRole_HidesTheAdminEntry()
    {
        _authorization.SetAuthorized("Ann");

        var menu = _context.Render<NavMenu>();

        Assert.DoesNotContain(menu.FindAll("a"), a => a.TextContent.Trim() == "Admin");
    }

    [Fact]
    public void Menu_Guest_HidesTheAdminEntryAndOffersLogin()
    {
        var menu = _context.Render<NavMenu>();

        Assert.DoesNotContain(menu.FindAll("a"), a => a.TextContent.Trim() == "Admin");
        Assert.Contains(menu.FindAll("a"), a => a.TextContent.Trim() == "Log in");
    }
}
