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

    [Fact]
    public async Task ShowPlace_MapDrawn_PassesThePlaceToTheMapWithoutDrawingAgain()
    {
        var map = Render();
        var place = new MapPlace(49.85, 24.04, "IMG_1.jpg", "Where the photo was taken", null);

        var shown = await map.InvokeAsync(() => map.Instance.ShowPlaceAsync(place).AsTask());
        await map.InvokeAsync(() => map.Instance.ShowPlaceAsync(place).AsTask());

        Assert.True(shown);
        var drawn = Assert.Single(_renderer.Maps);
        Assert.Equal([place, place], drawn.Places);
        Assert.Equal(0, drawn.Disposals);
    }

    [Fact]
    public async Task ShowPlace_MapCannotShowIt_SaysSo()
    {
        var map = Render();
        _renderer.Maps[0].CanShowPlaces = false;

        var shown = await map.InvokeAsync(() => map.Instance.ShowPlaceAsync(new MapPlace(1, 2, "a", "b", null)).AsTask());

        Assert.False(shown);
    }

    [Fact]
    public async Task ShowPlace_MapCouldNotBeDrawn_SaysSoAndDoesNotThrow()
    {
        _renderer.Fails = true;
        var map = Render();

        var shown = await map.InvokeAsync(() => map.Instance.ShowPlaceAsync(new MapPlace(1, 2, "a", "b", null)).AsTask());
        var cleared = await map.InvokeAsync(() => map.Instance.ClearPlaceAsync().AsTask());

        Assert.False(shown);
        Assert.False(cleared);
    }

    [Fact]
    public async Task ShowPlace_MapStillBeingDrawn_SaysNoMapYet()
    {
        var drawing = new TaskCompletionSource();
        _renderer.Drawing = drawing.Task;
        var map = Render();

        var shown = await map.InvokeAsync(() => map.Instance.ShowPlaceAsync(new MapPlace(1, 2, "a", "b", null)).AsTask());

        Assert.False(shown);
        await map.InvokeAsync(drawing.SetResult);
    }

    [Fact]
    public async Task ClearPlace_MapDrawn_AsksTheMapToDropItsTemporaryMarker()
    {
        var map = Render();

        var cleared = await map.InvokeAsync(() => map.Instance.ClearPlaceAsync().AsTask());

        Assert.True(cleared);
        Assert.Equal(1, Assert.Single(_renderer.Maps).PlaceClears);
    }

    [Fact]
    public async Task ShowPlace_MapRemoved_HasNoMapAnymore()
    {
        var instance = Render().Instance;
        await _context.DisposeComponentsAsync();

        var shown = await instance.ShowPlaceAsync(new MapPlace(1, 2, "a", "b", null));

        Assert.False(shown);
        Assert.Empty(Assert.Single(_renderer.Maps).Places);
    }

    private IRenderedComponent<TripMap> Render() =>
        _context.Render<TripMap>(parameters => parameters
            .Add(m => m.Route, Route)
            .Add(m => m.Markers, []));
}
