using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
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

    public TripDetailsPageTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddMudServices();
        _context.Services.AddSingleton<IApiClient>(_api);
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
    public void TripDetails_TryAgain_LoadsTheTrip()
    {
        _api.AnswerTrip(Failure(new ApiError("client.network.unreachable", "Unreachable.", ErrorType.FAILURE)));
        _api.AnswerTrip(Success(Lviv));
        var page = Render(Lviv.Id);

        page.FindAll("button").Single(b => b.TextContent.Trim() == "Try again").Click();

        page.WaitForAssertion(() => Assert.Equal("Lviv weekend", page.Find("h1").TextContent.Trim()));
        Assert.Empty(page.FindAll("[role=alert]"));
    }

    [Fact]
    public void TripDetails_Waiting_ShowsProgressThenTheTrip()
    {
        var answer = new TaskCompletionSource<ApiResult<TripDto>>();
        _api.SingleTripAnswers.Enqueue(answer.Task);
        var page = Render(Lviv.Id);
        Assert.Single(page.FindAll("[aria-label='Loading the trip']"));

        answer.SetResult(Success(Lviv));

        page.WaitForAssertion(() => Assert.Equal("Lviv weekend", page.Find("h1").TextContent.Trim()));
        Assert.Empty(page.FindAll("[aria-label='Loading the trip']"));
    }

    [Fact]
    public void TripDetails_AnotherId_LoadsThatTripAndIgnoresTheLateAnswer()
    {
        var late = new TaskCompletionSource<ApiResult<TripDto>>();
        var odesa = Lviv with { Id = Guid.NewGuid(), Title = "Odesa" };
        _api.SingleTripAnswers.Enqueue(late.Task);
        _api.AnswerTrip(Success(odesa));
        var page = Render(Lviv.Id);

        page.Render(parameters => parameters.Add(p => p.Id, odesa.Id));
        late.SetResult(Success(Lviv));

        page.WaitForAssertion(() => Assert.Equal("Odesa", page.Find("h1").TextContent.Trim()));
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

    private IRenderedComponent<TripDetails> Render(Guid id) =>
        _context.Render<TripDetails>(parameters => parameters.Add(p => p.Id, id));

    private static string[] Facts(IRenderedComponent<TripDetails> page) =>
        page.FindAll(".trip-facts dd").Select(value => value.TextContent.Trim()).ToArray();

    private static ApiResult<TripDto> Success(TripDto trip) => ApiResult<TripDto>.Success(trip);

    private static ApiResult<TripDto> Failure(ApiError error) => ApiResult<TripDto>.Failure([error]);
}
