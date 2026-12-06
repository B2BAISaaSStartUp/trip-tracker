using AngleSharp.Dom;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Web.Models;
using TripTracker.Web.Pages;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Pages;

public sealed class AdminTripsPageTests : IAsyncLifetime
{
    private const string OwnerId = "6f0c1e4a-3b7d-4c52-9a1e-8d2f5b7c9e10";

    // A first render in a fresh process is slow, so the default wait of one second is too short.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly BunitContext _context = new();
    private readonly FakeApiClient _api = new();

    public AdminTripsPageTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddMudServices();
        _context.Services.AddSingleton<IApiClient>(_api);
        var authorization = _context.AddAuthorization();
        authorization.SetAuthorized("Root");
        authorization.SetRoles("Admin");
    }

    public Task InitializeAsync() => Task.CompletedTask;

    // MudBlazor registers services that can only be disposed asynchronously.
    public async Task DisposeAsync() => await _context.DisposeAsync();

    [Fact]
    public void Trips_Loaded_ShowsEveryColumnOfTheNewestFirstPage()
    {
        var page = Open(TestAdmin.Trip("Lviv"));

        var row = Assert.Single(page.FindAll("tbody tr"));
        Assert.Equal(
            ["Lviv", "6f0c1e4a", "1 Jul 2026", "9 Jul 2026", "Public", "Visible", "Hide"],
            row.QuerySelectorAll("td").Select(c => c.TextContent.Trim()));
        Assert.Equal(new ListModerationTripsQuery(), Assert.Single(_api.AdminTripQueries));
        Assert.Equal("Trips", Assert.Single(page.FindAll("nav[aria-label='Admin sections'] a[aria-current='page']")).TextContent.Trim());
        Assert.Equal(3, page.FindAll("nav[aria-label='Admin sections'] a").Count);
    }

    [Fact]
    public void Trips_Loaded_ShowsTheOwnerShortenedWithTheFullIdInTheTitle()
    {
        var page = Open(TestAdmin.Trip("Lviv"));

        var owner = page.Find("tbody .admin-owner");
        Assert.Equal("6f0c1e4a", owner.TextContent.Trim());
        Assert.Equal(OwnerId, owner.GetAttribute("title"));
        Assert.DoesNotContain(OwnerId, page.Find("tbody tr").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void Trips_HiddenOne_IsMarkedAndOffersRestoreInsteadOfHide()
    {
        var page = Open(TestAdmin.Trip("Lviv"), TestAdmin.Trip("Odesa", hidden: true));

        var shown = RowOf(page, "Lviv");
        var hidden = RowOf(page, "Odesa");
        Assert.Contains("Visible", shown.TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("admin-row-hidden", shown.ClassName, StringComparison.Ordinal);
        Assert.Contains("Hidden", hidden.TextContent, StringComparison.Ordinal);
        Assert.Contains("admin-row-hidden", hidden.ClassName, StringComparison.Ordinal);
        Assert.Equal(["Restore"], hidden.QuerySelectorAll("button").Select(b => b.TextContent.Trim()));
        Assert.Equal(["Hide"], shown.QuerySelectorAll("button").Select(b => b.TextContent.Trim()));
    }

    [Fact]
    public void Trips_HiddenOneMadePrivateSince_ShowsItsAccessAndCanStillBeRestored()
    {
        var page = Open(TestAdmin.Trip("Odesa", hidden: true, TripAccessLevel.Private));

        var row = RowOf(page, "Odesa");
        Assert.Contains("Private", row.TextContent, StringComparison.Ordinal);
        Assert.False(Button(row, "Restore").HasAttribute("disabled"));
    }

    [Fact]
    public void Hide_TripNotPublic_IsNotOfferedAndSaysWhy()
    {
        // The list holds public and hidden trips only; this covers a trip whose access changed after loading.
        var page = Open(TestAdmin.Trip("Lviv", hidden: false, TripAccessLevel.ByLink));

        var button = Button(RowOf(page, "Lviv"), "Hide");

        Assert.True(button.HasAttribute("disabled"));
        Assert.Equal("Only public trips can be hidden.", button.GetAttribute("title"));
    }

    [Fact]
    public void Hide_Pressed_AsksForConfirmationAndCallsNothing()
    {
        var page = Open(TestAdmin.Trip("Lviv"));

        Button(RowOf(page, "Lviv"), "Hide").Click();

        var row = RowOf(page, "Lviv");
        Assert.Contains("Hide this trip from everyone except its owner?", row.TextContent, StringComparison.Ordinal);
        Assert.Equal(["Confirm", "Cancel"], row.QuerySelectorAll("button").Select(b => b.TextContent.Trim()));
        Assert.Empty(_api.Actions);
    }

    [Fact]
    public void Hide_Cancelled_CallsNothing()
    {
        var page = Open(TestAdmin.Trip("Lviv"));
        Button(RowOf(page, "Lviv"), "Hide").Click();

        Button(RowOf(page, "Lviv"), "Cancel").Click();

        Assert.Empty(_api.Actions);
        Assert.Single(_api.AdminTripQueries);
        Assert.Equal(["Hide"], RowOf(page, "Lviv").QuerySelectorAll("button").Select(b => b.TextContent.Trim()));
    }

    [Fact]
    public void Hide_Confirmed_CallsTheApiOnceForTheTripAndRefreshesTheList()
    {
        var lviv = TestAdmin.Trip("Lviv");
        var page = Open(lviv);
        _api.AnswerAdminTrips(Success(TestAdmin.Page(1, 20, 1, lviv with { IsHidden = true })));
        Button(RowOf(page, "Lviv"), "Hide").Click();

        Button(RowOf(page, "Lviv"), "Confirm").Click();

        page.WaitForAssertion(() => Assert.Contains("Hidden", RowOf(page, "Lviv").TextContent, StringComparison.Ordinal), Patience);
        Assert.Equal([("hide", lviv.Id)], _api.Actions);
        Assert.Equal(2, _api.AdminTripQueries.Count);
        Assert.Equal(["Restore"], RowOf(page, "Lviv").QuerySelectorAll("button").Select(b => b.TextContent.Trim()));
    }

    [Fact]
    public void Restore_Confirmed_CallsTheApiOnceForTheTripAndRefreshesTheList()
    {
        var odesa = TestAdmin.Trip("Odesa", hidden: true);
        var page = Open(odesa);
        _api.AnswerAdminTrips(Success(TestAdmin.Page(1, 20, 1, odesa with { IsHidden = false })));
        Button(RowOf(page, "Odesa"), "Restore").Click();
        Assert.Contains("Make this trip visible again?", RowOf(page, "Odesa").TextContent, StringComparison.Ordinal);

        Button(RowOf(page, "Odesa"), "Confirm").Click();

        page.WaitForAssertion(() => Assert.Contains("Visible", RowOf(page, "Odesa").TextContent, StringComparison.Ordinal), Patience);
        Assert.Equal([("restore", odesa.Id)], _api.Actions);
    }

    [Fact]
    public void Hide_ServerSaysNotPublic_ShowsTheFixedTextAndNotTheServers()
    {
        var lviv = TestAdmin.Trip("Lviv");
        var odesa = TestAdmin.Trip("Odesa");
        var page = Open(lviv, odesa);
        _api.ActionAnswers.Enqueue(Task.FromResult(ApiResult.Failure(
            [new ApiError("trip.moderation.not.public", "RAW server text: only public trips", ErrorType.CONFLICT)])));
        Button(RowOf(page, "Lviv"), "Hide").Click();

        Button(RowOf(page, "Lviv"), "Confirm").Click();

        Assert.Equal(
            "Only public trips can be hidden. The owner may have changed this trip.",
            RowOf(page, "Lviv").QuerySelector("[role=alert]")!.TextContent.Trim());
        Assert.Empty(RowOf(page, "Odesa").QuerySelectorAll("[role=alert]"));
        Assert.DoesNotContain("RAW server text", page.Markup, StringComparison.Ordinal);
        Assert.Single(_api.AdminTripQueries);
    }

    [Fact]
    public void Restore_TripGone_ShowsAFixedTextAndNotTheServers()
    {
        var page = Open(TestAdmin.Trip("Odesa", hidden: true));
        _api.ActionAnswers.Enqueue(Task.FromResult(ApiResult.Failure(
            [new ApiError("trip.not.found", "RAW trip row 17 missing", ErrorType.NOT_FOUND)])));
        Button(RowOf(page, "Odesa"), "Restore").Click();

        Button(RowOf(page, "Odesa"), "Confirm").Click();

        Assert.Equal(
            "This item no longer exists. Refresh the list.",
            RowOf(page, "Odesa").QuerySelector("[role=alert]")!.TextContent.Trim());
        Assert.DoesNotContain("RAW", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Hide_ApiCallRunning_DisablesEveryButtonAndCallsOnce()
    {
        var lviv = TestAdmin.Trip("Lviv");
        var page = Open(lviv, TestAdmin.Trip("Odesa"));
        var running = new TaskCompletionSource<ApiResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _api.ActionAnswers.Enqueue(running.Task);
        _api.AnswerAdminTrips(Success(TestAdmin.Page(1, 20, 2, lviv with { IsHidden = true }, TestAdmin.Trip("Odesa"))));
        Button(RowOf(page, "Lviv"), "Hide").Click();

        Button(RowOf(page, "Lviv"), "Confirm").Click();

        Assert.All(page.FindAll("tbody button"), b => Assert.True(b.HasAttribute("disabled")));
        Assert.All(page.FindAll("nav[aria-label='Pages'] button"), b => Assert.True(b.HasAttribute("disabled")));
        Assert.Single(_api.Actions);

        // Completed on the renderer's own dispatcher, where the page continues after its await.
        await page.InvokeAsync(() => running.SetResult(ApiResult.Success()));

        page.WaitForAssertion(() => Assert.Contains("Hidden", RowOf(page, "Lviv").TextContent, StringComparison.Ordinal), Patience);
        Assert.Single(_api.Actions);
        Assert.DoesNotContain(page.FindAll("tbody button"), b => b.HasAttribute("disabled"));
    }

    [Fact]
    public void Pager_MorePages_AsksForTheRightPage()
    {
        _api.AnswerAdminTrips(Success(TestAdmin.Page(1, 20, 45, TestAdmin.Trip("Lviv"))));
        _api.AnswerAdminTrips(Success(TestAdmin.Page(2, 20, 45, TestAdmin.Trip("Odesa"))));
        _api.AnswerAdminTrips(Success(TestAdmin.Page(1, 20, 45, TestAdmin.Trip("Lviv"))));
        var page = _context.Render<AdminTrips>();
        Assert.Contains("Page 1 of 3 · 45 trips", page.Find("nav[aria-label='Pages']").TextContent, StringComparison.Ordinal);
        Assert.True(PagerButton(page, "Previous").HasAttribute("disabled"));

        PagerButton(page, "Next").Click();
        page.WaitForAssertion(() => Assert.Contains("Odesa", page.Markup, StringComparison.Ordinal), Patience);
        PagerButton(page, "Previous").Click();

        page.WaitForAssertion(() => Assert.Contains("Lviv", page.Markup, StringComparison.Ordinal), Patience);
        Assert.Equal([1, 2, 1], _api.AdminTripQueries.Select(q => q.Page));
    }

    [Fact]
    public void Refresh_Pressed_LoadsTheSamePageAgain()
    {
        _api.AnswerAdminTrips(Success(TestAdmin.Page(1, 20, 25, TestAdmin.Trip("Lviv"))));
        _api.AnswerAdminTrips(Success(TestAdmin.Page(2, 20, 25, TestAdmin.Trip("Odesa"))));
        _api.AnswerAdminTrips(Success(TestAdmin.Page(2, 20, 25, TestAdmin.Trip("Kyiv"))));
        var page = _context.Render<AdminTrips>();
        PagerButton(page, "Next").Click();
        page.WaitForAssertion(() => Assert.Contains("Odesa", page.Markup, StringComparison.Ordinal), Patience);

        PagerButton(page, "Refresh").Click();

        page.WaitForAssertion(() => Assert.Contains("Kyiv", page.Markup, StringComparison.Ordinal), Patience);
        Assert.Equal([1, 2, 2], _api.AdminTripQueries.Select(q => q.Page));
    }

    [Fact]
    public void Trips_None_ShowsTheEmptyState()
    {
        var page = Open();

        Assert.Equal("No trips to moderate", page.Find("h2").TextContent.Trim());
        Assert.Empty(page.FindAll("table"));
    }

    [Fact]
    public void Trips_Loading_ShowsAProgressIndicator()
    {
        _api.AdminTripAnswers.Enqueue(new TaskCompletionSource<ApiResult<PagedList<ModerationTripDto>>>().Task);

        var page = _context.Render<AdminTrips>();

        Assert.NotEmpty(page.FindAll("[aria-label='Loading the trips']"));
        Assert.Empty(page.FindAll("table"));
    }

    [Fact]
    public void Trips_ErrorThenRetry_ShowsAGenericMessageThenTheList()
    {
        _api.AnswerAdminTrips(ApiResult<PagedList<ModerationTripDto>>.Failure(
            [new ApiError("server.internal", "System.Exception: secret connection string", ErrorType.INTERNAL)]));
        _api.AnswerAdminTrips(Success(TestAdmin.Page(1, 20, 1, TestAdmin.Trip("Lviv"))));
        var page = _context.Render<AdminTrips>();
        Assert.Equal("This could not be loaded. Try again later.", page.Find("[role=alert]").TextContent.Trim());
        Assert.DoesNotContain("secret", page.Markup, StringComparison.Ordinal);

        page.FindAll("button").Single(b => b.TextContent.Trim() == "Try again").Click();

        page.WaitForAssertion(() => Assert.Single(page.FindAll("tbody tr")), Patience);
        Assert.Empty(page.FindAll("[role=alert]"));
    }

    private IRenderedComponent<AdminTrips> Open(params ModerationTripDto[] trips)
    {
        _api.AnswerAdminTrips(Success(TestAdmin.Page(1, 20, trips.Length, trips)));
        return _context.Render<AdminTrips>();
    }

    private static IElement RowOf(IRenderedComponent<AdminTrips> page, string title) =>
        page.FindAll("tbody tr").Single(row => row.TextContent.Contains(title, StringComparison.Ordinal));

    private static IElement Button(IElement row, string text) =>
        row.QuerySelectorAll("button").Single(b => b.TextContent.Trim() == text);

    private static IElement PagerButton(IRenderedComponent<AdminTrips> page, string text) =>
        page.FindAll("nav[aria-label='Pages'] button").Single(b => b.TextContent.Trim() == text);

    private static ApiResult<PagedList<ModerationTripDto>> Success(PagedList<ModerationTripDto> page) =>
        ApiResult<PagedList<ModerationTripDto>>.Success(page);
}
