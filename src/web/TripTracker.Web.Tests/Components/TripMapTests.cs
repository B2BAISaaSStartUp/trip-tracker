using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TripTracker.Web.Components;
using TripTracker.Web.Models;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Components;

public sealed class TripMapTests : IAsyncLifetime
{
    private static readonly MapPoint[] Route = [new(49.84, 24.03), new(49.85, 24.04)];

    private readonly BunitContext _context = new();
    private readonly FakeMapRenderer _renderer = new();

    public TripMapTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddMudServices();
        _context.Services.AddSingleton<IMapRenderer>(_renderer);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    // MudBlazor registers services that can only be disposed asynchronously.
    public async Task DisposeAsync() => await _context.DisposeAsync();

    [Fact]
    public void TripMap_Rendered_DrawsOnceIntoALabelledRegion()
    {
        var map = Render();

        map.Render();

        Assert.Equal(Route, Assert.Single(_renderer.Maps).Route);
        var region = map.Find("[role=region]");
        Assert.Equal("Map of the trip", region.GetAttribute("aria-label"));
        Assert.False(region.HasAttribute("hidden"));
        Assert.Empty(map.FindAll("[role=status]"));
    }

    [Fact]
    public void TripMap_CannotBeDrawn_SaysSoAndHidesTheEmptyBox()
    {
        _renderer.Fails = true;

        var map = Render();

        Assert.Equal("The map could not be shown.", map.Find("[role=status]").TextContent.Trim());
        Assert.True(map.Find("[role=region]").HasAttribute("hidden"));
    }

    [Fact]
    public async Task TripMap_Removed_DisposesTheMap()
    {
        Render();

        await _context.DisposeComponentsAsync();

        Assert.Equal(1, Assert.Single(_renderer.Maps).Disposals);
    }

    [Fact]
    public async Task TripMap_RemovedWhileDrawing_DisposesTheMapWhenItArrives()
    {
        var drawing = new TaskCompletionSource();
        _renderer.Drawing = drawing.Task;
        var map = Render();

        await _context.DisposeComponentsAsync();
        await map.InvokeAsync(drawing.SetResult);

        Assert.Equal(1, Assert.Single(_renderer.Maps).Disposals);
    }

    private IRenderedComponent<TripMap> Render() =>
        _context.Render<TripMap>(parameters => parameters
            .Add(m => m.Route, Route)
            .Add(m => m.Markers, []));
}
