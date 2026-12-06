using AngleSharp.Dom;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.Web.Models;
using TripTracker.Web.Pages;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Pages;

public sealed class AdminUsersPageTests : IAsyncLifetime
{
    // The account id inside TestTokens, which are built like the tokens the API issues.
    private static readonly Guid SignedInId = Guid.Parse("6f0c1e4a-3b7d-4c52-9a1e-8d2f5b7c9e10");

    // A first render in a fresh process is slow, so the default wait of one second is too short.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly BunitContext _context = new();
    private readonly FakeApiClient _api = new();
    private readonly BunitAuthorizationContext _authorization;

    public AdminUsersPageTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddMudServices();
        _context.Services.AddSingleton<IApiClient>(_api);
        _authorization = _context.AddAuthorization();
    }

    // The signed-in administrator, taken from a token the way the application takes it.
    public async Task InitializeAsync()
    {
        var clock = new FakeClock();
        var store = new MemoryTokenStore
        {
            Token = TestTokens.Create(clock.GetUtcNow().AddHours(1), name: "Root", role: "Admin"),
        };
        using var provider = new JwtAuthenticationStateProvider(store, clock);
        var user = (await provider.GetAuthenticationStateAsync()).User;

        _authorization.SetAuthorized("Root");
        _authorization.SetRoles("Admin");
        _authorization.SetClaims(user.Claims.ToArray());
    }

    // MudBlazor registers services that can only be disposed asynchronously.
    public async Task DisposeAsync() => await _context.DisposeAsync();

    [Fact]
    public void Users_Loaded_ShowsEveryColumnOfTheNewestFirstPage()
    {
        var ann = TestAdmin.User("ann@example.com", "Ann");
        var bob = TestAdmin.User("bob@example.com", "Bob", blocked: true);

        var page = Open(ann, bob);

        var rows = page.FindAll("tbody tr");
        Assert.Equal(2, rows.Count);
        Assert.Equal(
            ["ann@example.com", "Ann", "User", "Active", "1 Nov 2026", "Block"],
            rows[0].QuerySelectorAll("td").Select(c => c.TextContent.Trim()));
        Assert.Equal(
            ["bob@example.com", "Bob", "User", "Blocked", "1 Nov 2026", "Unblock"],
            rows[1].QuerySelectorAll("td").Select(c => c.TextContent.Trim()));
        Assert.Equal(new ListUsersQuery(), Assert.Single(_api.AdminUserQueries));
    }

    [Fact]
    public void Users_Loaded_MarksTheSignedInAccountAndTheOpenSection()
    {
        var self = TestAdmin.User("root@example.com", "Root", "Admin") with { Id = SignedInId };

        var page = Open(self, TestAdmin.User("ann@example.com", "Ann"));

        Assert.Contains("(you)", RowOf(page, "root@example.com").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain("(you)", RowOf(page, "ann@example.com").TextContent, StringComparison.Ordinal);
        var current = page.FindAll("nav[aria-label='Admin sections'] a[aria-current='page']");
        Assert.Equal("Users", Assert.Single(current).TextContent.Trim());
    }

    [Fact]
    public void Block_Pressed_AsksForConfirmationAndCallsNothing()
    {
        var ann = TestAdmin.User("ann@example.com", "Ann");
        var page = Open(ann);

        Button(RowOf(page, "ann@example.com"), "Block").Click();

        var row = RowOf(page, "ann@example.com");
        Assert.Contains("Block this account?", row.TextContent, StringComparison.Ordinal);
        Assert.Equal(["Confirm", "Cancel"], row.QuerySelectorAll("button").Select(b => b.TextContent.Trim()));
        Assert.Empty(_api.Actions);
    }

    [Fact]
    public void Block_Cancelled_CallsNothingAndOffersBlockAgain()
    {
        var ann = TestAdmin.User("ann@example.com", "Ann");
        var page = Open(ann);
        Button(RowOf(page, "ann@example.com"), "Block").Click();

        Button(RowOf(page, "ann@example.com"), "Cancel").Click();

        Assert.Empty(_api.Actions);
        Assert.Single(_api.AdminUserQueries);
        Assert.Equal(["Block"], RowOf(page, "ann@example.com").QuerySelectorAll("button").Select(b => b.TextContent.Trim()));
    }

    [Fact]
    public void Block_Confirmed_CallsTheApiOnceForTheRowAndRefreshesTheList()
    {
        var ann = TestAdmin.User("ann@example.com", "Ann");
        var page = Open(ann);
        _api.AnswerAdminUsers(Success(TestAdmin.Page(1, 20, 1, ann with { IsBlocked = true })));
        Button(RowOf(page, "ann@example.com"), "Block").Click();

        Button(RowOf(page, "ann@example.com"), "Confirm").Click();

        page.WaitForAssertion(() => Assert.Contains("Blocked", RowOf(page, "ann@example.com").TextContent, StringComparison.Ordinal), Patience);
        Assert.Equal([("block", ann.Id)], _api.Actions);
        Assert.Equal(2, _api.AdminUserQueries.Count);
        Assert.Equal(["Unblock"], RowOf(page, "ann@example.com").QuerySelectorAll("button").Select(b => b.TextContent.Trim()));
    }

    [Fact]
    public void Unblock_Confirmed_CallsTheApiOnceForTheRowAndRefreshesTheList()
    {
        var bob = TestAdmin.User("bob@example.com", "Bob", blocked: true);
        var page = Open(bob);
        _api.AnswerAdminUsers(Success(TestAdmin.Page(1, 20, 1, bob with { IsBlocked = false })));
        Button(RowOf(page, "bob@example.com"), "Unblock").Click();
        Assert.Contains("Unblock this account?", RowOf(page, "bob@example.com").TextContent, StringComparison.Ordinal);

        Button(RowOf(page, "bob@example.com"), "Confirm").Click();

        page.WaitForAssertion(() => Assert.Contains("Active", RowOf(page, "bob@example.com").TextContent, StringComparison.Ordinal), Patience);
        Assert.Equal([("unblock", bob.Id)], _api.Actions);
    }

    [Fact]
    public void Block_ServerRefuses_ShowsAGenericMessageNextToTheRowOnly()
    {
        // The roles may have changed since the list was loaded, so the button was still offered.
        var ann = TestAdmin.User("ann@example.com", "Ann");
        var bob = TestAdmin.User("bob@example.com", "Bob");
        var page = Open(ann, bob);
        _api.ActionAnswers.Enqueue(Task.FromResult(ApiResult.Failure(
            [new ApiError("auth.admin.cannot.be.blocked", "RAW server text: Admin 42", ErrorType.CONFLICT)])));
        Button(RowOf(page, "ann@example.com"), "Block").Click();

        Button(RowOf(page, "ann@example.com"), "Confirm").Click();

        var alert = RowOf(page, "ann@example.com").QuerySelector("[role=alert]");
        Assert.Equal("Administrator accounts cannot be blocked.", alert!.TextContent.Trim());
        Assert.Empty(RowOf(page, "bob@example.com").QuerySelectorAll("[role=alert]"));
        Assert.DoesNotContain("RAW server text", page.Markup, StringComparison.Ordinal);
        Assert.Single(_api.AdminUserQueries);
        Assert.Equal(["Block"], RowOf(page, "ann@example.com").QuerySelectorAll("button").Select(b => b.TextContent.Trim()));
    }

    [Fact]
    public void Block_UnexpectedFailure_ShowsAGenericMessageWithoutTheServerText()
    {
        var ann = TestAdmin.User("ann@example.com", "Ann");
        var page = Open(ann);
        _api.ActionAnswers.Enqueue(Task.FromResult(ApiResult.Failure(
            [new ApiError("server.internal", "System.InvalidOperationException at Secret.Class", ErrorType.INTERNAL)])));
        Button(RowOf(page, "ann@example.com"), "Block").Click();

        Button(RowOf(page, "ann@example.com"), "Confirm").Click();

        Assert.Equal(
            "The action failed. Try again later.",
            RowOf(page, "ann@example.com").QuerySelector("[role=alert]")!.TextContent.Trim());
        Assert.DoesNotContain("Secret", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Block_ApiCallRunning_DisablesEveryButtonAndCallsOnce()
    {
        var ann = TestAdmin.User("ann@example.com", "Ann");
        var bob = TestAdmin.User("bob@example.com", "Bob");
        var page = Open(ann, bob);
        var running = new TaskCompletionSource<ApiResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _api.ActionAnswers.Enqueue(running.Task);
        _api.AnswerAdminUsers(Success(TestAdmin.Page(1, 20, 2, ann with { IsBlocked = true }, bob)));
        Button(RowOf(page, "ann@example.com"), "Block").Click();

        Button(RowOf(page, "ann@example.com"), "Confirm").Click();

        Assert.All(page.FindAll("tbody button"), b => Assert.True(b.HasAttribute("disabled")));
        Assert.All(page.FindAll("nav[aria-label='Pages'] button"), b => Assert.True(b.HasAttribute("disabled")));
        Assert.Single(_api.Actions);

        // Completed on the renderer's own dispatcher, where the page continues after its await.
        await page.InvokeAsync(() => running.SetResult(ApiResult.Success()));

        page.WaitForAssertion(() => Assert.Contains("Blocked", RowOf(page, "ann@example.com").TextContent, StringComparison.Ordinal), Patience);
        Assert.Single(_api.Actions);
        Assert.DoesNotContain(page.FindAll("tbody button"), b => b.HasAttribute("disabled"));
    }

    [Fact]
    public void Block_AdministratorRow_IsNotOfferedAndSaysWhy()
    {
        var page = Open(TestAdmin.User("other@example.com", "Other", "Admin"));

        var button = Button(RowOf(page, "other@example.com"), "Block");

        Assert.True(button.HasAttribute("disabled"));
        Assert.Equal("Administrator accounts cannot be blocked.", button.GetAttribute("title"));
        Assert.Empty(_api.Actions);
    }

    [Fact]
    public void Block_SignedInAccountRow_IsNotOfferedAndSaysWhy()
    {
        // Not an administrator by the list, for example because the role changed since it was loaded.
        var self = TestAdmin.User("me@example.com", "Me") with { Id = SignedInId };
        var page = Open(self);

        var button = Button(RowOf(page, "me@example.com"), "Block");

        Assert.True(button.HasAttribute("disabled"));
        Assert.Equal("You cannot block your own account.", button.GetAttribute("title"));
    }

    [Fact]
    public void Block_OrdinaryOtherAccountRow_IsOffered()
    {
        var page = Open(TestAdmin.User("ann@example.com", "Ann"));

        var button = Button(RowOf(page, "ann@example.com"), "Block");

        Assert.False(button.HasAttribute("disabled"));
        Assert.Null(button.GetAttribute("title"));
    }

    [Fact]
    public void Unblock_BlockedAccountRow_IsOfferedEvenForTheSignedInAccount()
    {
        var self = TestAdmin.User("me@example.com", "Me", blocked: true) with { Id = SignedInId };
        var page = Open(self);

        Assert.False(Button(RowOf(page, "me@example.com"), "Unblock").HasAttribute("disabled"));
    }

    [Fact]
    public void Pager_MorePages_ShowsThePositionAndAsksForTheNextPage()
    {
        _api.AnswerAdminUsers(Success(TestAdmin.Page(1, 20, 25, TestAdmin.User("ann@example.com", "Ann"))));
        _api.AnswerAdminUsers(Success(TestAdmin.Page(2, 20, 25, TestAdmin.User("zed@example.com", "Zed"))));
        var page = _context.Render<AdminUsers>();
        Assert.Contains("Page 1 of 2 · 25 users", page.Find("nav[aria-label='Pages']").TextContent, StringComparison.Ordinal);
        Assert.True(PagerButton(page, "Previous").HasAttribute("disabled"));

        PagerButton(page, "Next").Click();

        page.WaitForAssertion(() => Assert.Contains("zed@example.com", page.Markup, StringComparison.Ordinal), Patience);
        Assert.Equal([1, 2], _api.AdminUserQueries.Select(q => q.Page));
        Assert.True(PagerButton(page, "Next").HasAttribute("disabled"));
        Assert.False(PagerButton(page, "Previous").HasAttribute("disabled"));
    }

    [Fact]
    public void Pager_PreviousPressed_AsksForThePreviousPage()
    {
        _api.AnswerAdminUsers(Success(TestAdmin.Page(2, 20, 25, TestAdmin.User("zed@example.com", "Zed"))));
        _api.AnswerAdminUsers(Success(TestAdmin.Page(1, 20, 25, TestAdmin.User("ann@example.com", "Ann"))));
        var page = _context.Render<AdminUsers>();

        PagerButton(page, "Previous").Click();

        page.WaitForAssertion(() => Assert.Contains("ann@example.com", page.Markup, StringComparison.Ordinal), Patience);
        Assert.Equal([1, 1], _api.AdminUserQueries.Select(q => q.Page));
    }

    [Fact]
    public void Block_LastAccountOfTheLastPage_ThenShowsThePreviousPage()
    {
        var zed = TestAdmin.User("zed@example.com", "Zed");
        _api.AnswerAdminUsers(Success(TestAdmin.Page(1, 20, 21, TestAdmin.User("ann@example.com", "Ann"))));
        _api.AnswerAdminUsers(Success(TestAdmin.Page(2, 20, 21, zed)));
        var page = _context.Render<AdminUsers>();
        PagerButton(page, "Next").Click();
        // After the action the second page is empty, because another administrator removed the account.
        _api.AnswerAdminUsers(Success(TestAdmin.Page<UserDto>(2, 20, 20)));
        _api.AnswerAdminUsers(Success(TestAdmin.Page(1, 20, 20, TestAdmin.User("ann@example.com", "Ann"))));
        Button(RowOf(page, "zed@example.com"), "Block").Click();

        Button(RowOf(page, "zed@example.com"), "Confirm").Click();

        page.WaitForAssertion(() => Assert.Contains("ann@example.com", page.Markup, StringComparison.Ordinal), Patience);
        Assert.Equal([1, 2, 2, 1], _api.AdminUserQueries.Select(q => q.Page));
    }

    [Fact]
    public void Refresh_Pressed_LoadsTheSamePageAgain()
    {
        _api.AnswerAdminUsers(Success(TestAdmin.Page(1, 20, 25, TestAdmin.User("ann@example.com", "Ann"))));
        _api.AnswerAdminUsers(Success(TestAdmin.Page(2, 20, 25, TestAdmin.User("zed@example.com", "Zed"))));
        _api.AnswerAdminUsers(Success(TestAdmin.Page(2, 20, 25, TestAdmin.User("yan@example.com", "Yan"))));
        var page = _context.Render<AdminUsers>();
        PagerButton(page, "Next").Click();
        page.WaitForAssertion(() => Assert.Contains("zed@example.com", page.Markup, StringComparison.Ordinal), Patience);

        PagerButton(page, "Refresh").Click();

        page.WaitForAssertion(() => Assert.Contains("yan@example.com", page.Markup, StringComparison.Ordinal), Patience);
        Assert.Equal([1, 2, 2], _api.AdminUserQueries.Select(q => q.Page));
    }

    [Fact]
    public void Users_None_ShowsTheEmptyState()
    {
        var page = Open();

        Assert.Equal("No users", page.Find("h2").TextContent.Trim());
        Assert.Empty(page.FindAll("table"));
    }

    [Fact]
    public void Users_Loading_ShowsAProgressIndicator()
    {
        _api.AdminUserAnswers.Enqueue(new TaskCompletionSource<ApiResult<PagedList<UserDto>>>().Task);

        var page = _context.Render<AdminUsers>();

        Assert.NotEmpty(page.FindAll("[aria-label='Loading the users']"));
        Assert.Empty(page.FindAll("table"));
    }

    [Fact]
    public void Users_ErrorThenRetry_ShowsAGenericMessageThenTheList()
    {
        _api.AnswerAdminUsers(ApiResult<PagedList<UserDto>>.Failure(
            [new ApiError("server.internal", "System.Exception: secret connection string", ErrorType.INTERNAL)]));
        _api.AnswerAdminUsers(Success(TestAdmin.Page(1, 20, 1, TestAdmin.User("ann@example.com", "Ann"))));
        var page = _context.Render<AdminUsers>();
        Assert.Equal("This could not be loaded. Try again later.", page.Find("[role=alert]").TextContent.Trim());
        Assert.DoesNotContain("secret", page.Markup, StringComparison.Ordinal);

        page.FindAll("button").Single(b => b.TextContent.Trim() == "Try again").Click();

        page.WaitForAssertion(() => Assert.Single(page.FindAll("tbody tr")), Patience);
        Assert.Empty(page.FindAll("[role=alert]"));
    }

    [Theory]
    [InlineData("client.access.forbidden", ErrorType.FORBIDDEN, "You are not allowed to see this.")]
    [InlineData("client.network.unreachable", ErrorType.FAILURE, "Could not reach the server. Check your connection and try again.")]
    public void Users_LoadRefused_ShowsTheMatchingGenericMessage(string code, ErrorType type, string expected)
    {
        _api.AnswerAdminUsers(ApiResult<PagedList<UserDto>>.Failure([new ApiError(code, "technical text", type)]));

        var page = _context.Render<AdminUsers>();

        Assert.Equal(expected, page.Find("[role=alert]").TextContent.Trim());
    }

    private IRenderedComponent<AdminUsers> Open(params UserDto[] users)
    {
        _api.AnswerAdminUsers(Success(TestAdmin.Page(1, 20, users.Length, users)));
        return _context.Render<AdminUsers>();
    }

    private static IElement RowOf(IRenderedComponent<AdminUsers> page, string email) =>
        page.FindAll("tbody tr").Single(row => row.TextContent.Contains(email, StringComparison.Ordinal));

    private static IElement Button(IElement row, string text) =>
        row.QuerySelectorAll("button").Single(b => b.TextContent.Trim() == text);

    private static IElement PagerButton(IRenderedComponent<AdminUsers> page, string text) =>
        page.FindAll("nav[aria-label='Pages'] button").Single(b => b.TextContent.Trim() == text);

    private static ApiResult<PagedList<UserDto>> Success(PagedList<UserDto> page) =>
        ApiResult<PagedList<UserDto>>.Success(page);
}
