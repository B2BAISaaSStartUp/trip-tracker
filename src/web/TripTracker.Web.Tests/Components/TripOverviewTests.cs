using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TripTracker.SharedKernel.TripTracker.Tracking;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Web.Components;
using TripTracker.Web.Models;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Components;

/// <summary>What the pages that show a trip do not cover themselves.</summary>
public sealed class TripOverviewTests : IAsyncLifetime
{
    private readonly BunitContext _context = new();
    private readonly FakeApiClient _api = new();
    private readonly FakeMapRenderer _maps = new();

    public TripOverviewTests()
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
    public async Task TripOverview_RemovedWhileLoading_CancelsTheCallsAndDrawsNoMap()
    {
        var route = new TaskCompletionSource<ApiResult<IReadOnlyList<TrackPointDto>>>();
        _api.RouteAnswer = route.Task;
        var overview = _context.Render<TripOverview>(parameters => parameters
            .Add(o => o.TripId, Guid.NewGuid())
            .Add(o => o.StartDate, new DateOnly(2026, 7, 1))
            .Add(o => o.EndDate, new DateOnly(2026, 7, 9))
            .Add(o => o.AccessLevel, TripAccessLevel.Private));

        await _context.DisposeComponentsAsync();
        await overview.InvokeAsync(() => route.SetResult(
            ApiResult<IReadOnlyList<TrackPointDto>>.Success([TestTrips.Point(49.84, 24.03)])));

        Assert.Equal(3, _api.TripPartTokens.Count);
        Assert.All(_api.TripPartTokens, token => Assert.True(token.IsCancellationRequested));
        Assert.Empty(_maps.Maps);
    }
}
