using Bunit;
using Bunit.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TripTracker.SharedKernel.TripTracker.Administration;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.Web.Models;
using TripTracker.Web.Pages;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Pages;

/// <summary>The statistics on the first page of the administrator's section.</summary>
public sealed class AdminOverviewPageTests : IAsyncLifetime
{
    // A first render in a fresh process is slow, so the default wait of one second is too short.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly BunitContext _context = new();
    private readonly FakeApiClient _api = new();

    public AdminOverviewPageTests()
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
    public void Statistics_Loaded_ShowsTheTotalsWithReadableNumbersAndSizes()
    {
        _api.AnswerStatistics(Success(new SystemStatisticsDto(1_234, 56, 5_368_709_120)));

        var page = _context.Render<Admin>();

        Assert.Equal(
            [("Users", "1,234"), ("Trips", "56"), ("Photo storage", "5.0 GB")],
            page.FindAll("dl > div").Select(d => (d.QuerySelector("dt")!.TextContent.Trim(), d.QuerySelector("dd")!.TextContent.Trim())));
        Assert.Equal(1, _api.StatisticsCalls);
    }

    [Fact]
    public void Statistics_Loaded_GivesTheExactStorageInBytesAsTheTitle()
    {
        _api.AnswerStatistics(Success(new SystemStatisticsDto(1, 2, 1_536)));

        var page = _context.Render<Admin>();

        var storage = page.FindAll("dd").Single(d => d.TextContent.Trim() == "1.5 KB");
        Assert.Equal("1,536 bytes", storage.GetAttribute("title"));
    }

    [Fact]
    public void Statistics_Nothing_ShowsZeros()
    {
        _api.AnswerStatistics(Success(new SystemStatisticsDto(0, 0, 0)));

        var page = _context.Render<Admin>();

        Assert.Equal(["0", "0", "0 B"], page.FindAll("dd").Select(d => d.TextContent.Trim()));
    }

    [Fact]
    public void Statistics_Loading_ShowsAProgressIndicatorAndTheSectionLinks()
    {
        _api.StatisticsAnswers.Enqueue(new TaskCompletionSource<ApiResult<SystemStatisticsDto>>().Task);

        var page = _context.Render<Admin>();

        Assert.NotEmpty(page.FindAll("[aria-label='Loading the statistics']"));
        Assert.Empty(page.FindAll("dl"));
        Assert.Equal(["Overview", "Users", "Trips"], page.FindAll("nav[aria-label='Admin sections'] a").Select(a => a.TextContent.Trim()));
    }

    [Fact]
    public void Statistics_Failed_ShowsAGenericMessageAndKeepsTheLinksToUsersAndTrips()
    {
        _api.AnswerStatistics(ApiResult<SystemStatisticsDto>.Failure(
            [new ApiError("server.internal", "System.Exception: secret storage path", ErrorType.INTERNAL)]));

        var page = _context.Render<Admin>();

        Assert.Equal("This could not be loaded. Try again later.", page.Find("[role=alert]").TextContent.Trim());
        Assert.DoesNotContain("secret", page.Markup, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("dl"));
        var links = page.FindAll("nav[aria-label='Admin sections'] a");
        Assert.Equal(["admin", "admin/users", "admin/trips"], links.Select(a => a.GetAttribute("href")));
    }

    [Fact]
    public void Statistics_FailedThenTryAgain_ShowsTheTotals()
    {
        _api.AnswerStatistics(ApiResult<SystemStatisticsDto>.Failure(
            [new ApiError("client.network.unreachable", "Could not reach the server.", ErrorType.FAILURE)]));
        _api.AnswerStatistics(Success(new SystemStatisticsDto(3, 4, 2_048)));
        var page = _context.Render<Admin>();
        Assert.Equal(
            "Could not reach the server. Check your connection and try again.",
            page.Find("[role=alert]").TextContent.Trim());

        page.FindAll("button").Single(b => b.TextContent.Trim() == "Try again").Click();

        page.WaitForAssertion(() => Assert.Equal(["3", "4", "2.0 KB"], page.FindAll("dd").Select(d => d.TextContent.Trim())), Patience);
        Assert.Empty(page.FindAll("[role=alert]"));
        Assert.Equal(2, _api.StatisticsCalls);
    }

    [Fact]
    public void Statistics_NotAllowed_ShowsTheMatchingGenericMessage()
    {
        _api.AnswerStatistics(ApiResult<SystemStatisticsDto>.Failure(
            [new ApiError("client.access.forbidden", "technical text", ErrorType.FORBIDDEN)]));

        var page = _context.Render<Admin>();

        Assert.Equal("You are not allowed to see this.", page.Find("[role=alert]").TextContent.Trim());
    }

    private static ApiResult<SystemStatisticsDto> Success(SystemStatisticsDto statistics) =>
        ApiResult<SystemStatisticsDto>.Success(statistics);
}
